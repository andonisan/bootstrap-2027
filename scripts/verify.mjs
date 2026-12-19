#!/usr/bin/env node
import { spawn, spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { appendFileSync, cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, realpathSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { availableParallelism, tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { keepsReleaseOutput } from './release-output/release-output.mjs';

const HELP = `Every check of the repository, as named steps. \`aspire do ci\` runs them in parallel through
the AppHost's CiPipeline.cs, which reads --list and runs each one with --step.

  node scripts/verify.mjs               run every step here, in dependency order, and print a summary
  node scripts/verify.mjs --list        the steps and their dependencies, as JSON
  node scripts/verify.mjs --step <id>   one step; exit 1 if it fails

A step that cannot run here prints SKIP and the reason. With CI set, a SKIP fails.
Each step appends its verdict and duration to .verify/timings.jsonl, which scripts/health.mjs reads.`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

const ROOT = fileURLToPath(new URL('..', import.meta.url));
const OUT = join(ROOT, '.verify');
const COVERAGE = join(OUT, 'coverage');
const MERGED = join(COVERAGE, 'merged/Cobertura.xml');
const FUNCTIONAL_SKIPPED = join(OUT, 'functional-skipped');
const POSTGRES_IMAGE = `docker.io/library/postgres:${postgresTag()}`;
const MAILPIT_IMAGE = 'docker.io/axllent/mailpit:v1.34.1';
const IMAGES = {
  semgrep: 'docker.io/semgrep/semgrep:1.188.0',
  gitleaks: 'docker.io/zricethezav/gitleaks:v8.30.1',
  trivy: 'docker.io/aquasec/trivy:0.77.0',
  vale: 'docker.io/jdkato/vale:v3.30.0',
};
const NPX = {
  aislop: 'aislop@0.24.0',
  slopcheck: 'slopcheck@0.2.0',
  aiGuard: ['eslint-plugin-ai-guard@1.4.10', '@typescript-eslint/parser@8.75.0', 'typescript@6.0.3', 'eslint@10.16.0'],
};
function postgresTag() {
  const source = readFileSync(join(ROOT, 'src/Bootstrap.AppHost/PostgresImage.cs'), 'utf8');
  const tag = /const string Tag = "([^"]+)";/.exec(source)?.[1];
  if (!tag) throw new Error('src/Bootstrap.AppHost/PostgresImage.cs has no `const string Tag = "...";`');
  return tag;
}
const NO_TELEMETRY = { ...process.env, DO_NOT_TRACK: '1', AISLOP_NO_TELEMETRY: '1' };
const OWN_APPHOST = Object.fromEntries(Object.entries(process.env)
  .filter(([name]) => name !== 'ASPIRE_BACKCHANNEL_PATH' && !name.startsWith('ASPIRE_CLI_')));

const PASS = 'PASS';
const FAIL = 'FAIL';
const SKIP = 'SKIP';

function run(cmd, args, { cwd = ROOT, env = process.env } = {}) {
  return new Promise((resolve) => {
    const child = spawn(cmd, args, { cwd, env, stdio: 'inherit' });
    child.on('error', (error) => {
      console.error(`${cmd}: ${error.message}`);
      resolve(false);
    });
    child.on('close', (code) => resolve(code === 0));
  });
}

const quiet = (cmd, args, opts = {}) => {
  const r = spawnSync(cmd, args, { encoding: 'utf8', timeout: 300_000, ...opts });
  return r.status === 0 ? r.stdout : null;
};
const has = (cmd) => quiet(cmd, ['--version']) !== null;
const verdict = async (ok) => ((await ok) ? PASS : FAIL);
const all = async (...steps) => {
  for (const step of steps) if (!(await step())) return false;
  return true;
};

const containers = ['docker', 'podman'].find((cli) => quiet(cli, ['info'], { timeout: 30_000 }) !== null) ?? null;
const noContainers = [SKIP, 'no container runtime: neither docker nor podman answered `info`'];

const pnpm = (...args) => run('pnpm', args);
const web = (...args) => run('pnpm', ['--filter', '@bootstrap/web', 'exec', ...args]);
const dotnet = (...args) => run('dotnet', args);
const npx = (args, opts) => has('npx') ? verdict(run('npx', ['--yes', ...args], opts)) : [SKIP, 'no npx on the PATH'];

function tracked(...patterns) {
  const out = quiet('git', ['ls-files', '-z', '-co', '--exclude-standard', '--deduplicate', '--', ...patterns], { cwd: ROOT });
  if (out === null) throw new Error('git ls-files failed');
  return out.split('\0').filter((file) => file && existsSync(join(ROOT, file)));
}

const PROSE = () => tracked('*.md', ':!src/Bootstrap.Analyzers/AnalyzerReleases.*.md');

async function prose() {
  const files = PROSE();
  if (has('vale')) return verdict(all(() => run('vale', ['sync']), () => run('vale', ['--output=line', ...files])));
  if (!containers) return [SKIP, `no vale CLI and no container runtime to run ${IMAGES.vale}`];
  const vale = (...args) => run(containers, ['run', '--rm', '-v', `${ROOT}:/src:Z`, '-w', '/src', IMAGES.vale, ...args]);
  return verdict(all(() => vale('sync'), () => vale('--output=line', ...files)));
}

const exitStep = (cmd, args, skipExitCode, why) => {
  const r = spawnSync(cmd, args, { cwd: ROOT, stdio: 'inherit' });
  if (r.status === 0) return PASS;
  return r.status === skipExitCode ? [SKIP, why] : FAIL;
};
const changeBase = () => process.env.BASE_REF
  ?? (quiet('git', ['rev-parse', '--verify', '-q', 'origin/main'], { cwd: ROOT }) ? quiet('git', ['merge-base', 'HEAD', 'origin/main'], { cwd: ROOT })?.trim() : 'HEAD');

async function slopwatch() {
  const baseline = JSON.parse(readFileSync(join(ROOT, '.slopwatch/baseline.json'), 'utf8'));
  if (baseline.entries.length) {
    console.error(`.slopwatch/baseline.json has ${baseline.entries.length} entries: fix them instead of accepting them`);
    return FAIL;
  }
  const files = tracked('*.cs', '*.razor', '*.cshtml', '*.csproj', '*.props', '*.targets');
  return verdict(dotnet('tool', 'run', 'slopwatch', '--', 'analyze', '--fail-on', 'warning', '--files', ...files));
}

function startAppHost() {
  return new Promise((resolve, reject) => {
    const host = spawn('dotnet', ['run', '--project', 'tests/Bootstrap.EndToEnd.Host', '--no-build', '-c', 'Release'],
      { cwd: ROOT, env: OWN_APPHOST, stdio: ['pipe', 'pipe', 'inherit'] });
    const stop = () => new Promise((done) => {
      if (host.exitCode !== null) return done();
      const kill = setTimeout(() => host.kill('SIGKILL'), 60_000);
      host.on('close', () => { clearTimeout(kill); done(); });
      host.stdin.end();
    });
    let out = '';
    host.stdout.on('data', (chunk) => {
      process.stdout.write(chunk);
      out += chunk;
      const url = /^E2E_BASE_URL=(\S+)$/m.exec(out)?.[1];
      const mailpit = /^E2E_MAILPIT_URL=(\S+)$/m.exec(out)?.[1];
      if (url && mailpit) resolve({ url, mailpit, stop });
    });
    host.on('close', (code) => reject(new Error(`the end-to-end AppHost exited (${code}) before printing the web URL`)));
  });
}

async function playwright() {
  const { url, mailpit, stop } = await startAppHost();
  try {
    return await all(
      () => web('playwright', 'install', 'chromium'),
      () => run('pnpm', ['--filter', '@bootstrap/web', 'exec', 'playwright', 'test'], { env: { ...process.env, E2E_BASE_URL: url, E2E_MAILPIT_URL: mailpit } }),
    );
  } finally {
    await stop();
  }
}

const e2e = () => containers ? verdict(keepsReleaseOutput(ROOT, playwright)) : noContainers;

const STRYKER_NET = { api: 'stryker-config.json', messaging: 'stryker-messaging.json', notifications: 'stryker-notifications.json', flags: 'stryker-flags.json' };
const strykerNet = (config, out) => () => withPostgres((server) => run('dotnet', ['tool', 'run', 'dotnet-stryker', '--', '-f', config, '-O', join(OUT, 'stryker', out),
  '--concurrency', String(availableParallelism())], { cwd: join(ROOT, 'tests/Bootstrap.UnitTests'), env: { ...process.env, BOOTSTRAP_TEST_CONNECTION: server } }));
const strykerJs = () => web('stryker', 'run');

function testProjects(suffix) {
  return readdirSync(join(ROOT, 'tests'))
    .filter((name) => name.endsWith(suffix) && existsSync(join(ROOT, 'tests', name, `${name}.csproj`)))
    .sort();
}

const SIZES = ['small', 'medium', 'large'];
function testSize(csproj) {
  const size = /<TestSize>([a-z]+)<\/TestSize>/.exec(csproj)?.[1];
  return SIZES.includes(size) ? size : null;
}

function sizedProjects(size) {
  const projects = readdirSync(join(ROOT, 'tests')).filter((name) => existsSync(join(ROOT, 'tests', name, `${name}.csproj`))).sort();
  const unsized = projects.filter((name) => !testSize(readFileSync(join(ROOT, 'tests', name, `${name}.csproj`), 'utf8')));
  if (unsized.length) throw new Error(`no <TestSize>small|medium|large</TestSize> in ${unsized.join(', ')}`);
  return projects.filter((name) => testSize(readFileSync(join(ROOT, 'tests', name, `${name}.csproj`), 'utf8')) === size);
}

const smallTests = () => verdict(all(...sizedProjects('small').filter((project) => project.endsWith('.UnitTests')).map((project) =>
  () => run('dotnet', ['test', '--project', `tests/${project}/${project}.csproj`, '--no-build', '-c', 'Release',
    '--filter-not-trait', 'Size=medium', '--filter-not-trait', 'Size=large'],
  { env: Object.fromEntries(Object.entries(process.env).filter(([name]) => name !== 'BOOTSTRAP_TEST_CONNECTION')) }))));

function dotnetTest(project, env) {
  rmSync(join(COVERAGE, project), { recursive: true, force: true });
  return run('dotnet', [
    'test', '--project', `tests/${project}/${project}.csproj`, '--no-build', '-c', 'Release',
    '--results-directory', join(COVERAGE, project),
    '--coverlet', '--coverlet-output-format', 'cobertura',
    '--coverlet-include', '[Bootstrap.Modules.*]*', '--coverlet-include', '[Bootstrap.BuildingBlocks]*',
    '--coverlet-exclude-by-file', '**/Migrations/*.cs',
  ], { env });
}

async function withPostgres(use) {
  const password = randomBytes(16).toString('hex');
  const id = quiet(containers, ['run', '-d', '--rm', '-e', `POSTGRES_PASSWORD=${password}`, '-p', '127.0.0.1::5432', POSTGRES_IMAGE,
    '-c', 'max_connections=500', '-c', 'fsync=off', '-c', 'synchronous_commit=off', '-c', 'full_page_writes=off'])?.trim();
  if (!id) throw new Error(`${containers} could not start ${POSTGRES_IMAGE}`);
  try {
    const port = quiet(containers, ['port', id, '5432'])?.trim().split('\n')[0].split(':').pop();
    const until = Date.now() + 120_000;
    const ready = ['exec', id, 'pg_isready', '-h', '127.0.0.1', '-U', 'postgres'];
    while (quiet(containers, ready, { timeout: 15_000 }) === null) {
      if (Date.now() > until) throw new Error('PostgreSQL did not answer within 2 minutes');
      await new Promise((resolve) => setTimeout(resolve, 1000));
    }
    return await use(`Host=127.0.0.1;Port=${port};Username=postgres;Password=${password}`);
  } finally {
    quiet(containers, ['rm', '-f', id]);
  }
}

async function withMailpit(use) {
  const id = quiet(containers, ['run', '-d', '--rm', '-p', '127.0.0.1::1025', '-p', '127.0.0.1::8025', MAILPIT_IMAGE])?.trim();
  if (!id) throw new Error(`${containers} could not start ${MAILPIT_IMAGE}`);
  try {
    const port = (inner) => quiet(containers, ['port', id, inner])?.trim().split('\n')[0].split(':').pop();
    const http = `http://127.0.0.1:${port('8025')}`;
    const until = Date.now() + 60_000;
    while (!(await fetch(`${http}/readyz`).then((r) => r.ok, () => false))) {
      if (Date.now() > until) throw new Error('Mailpit did not answer within a minute');
      await new Promise((resolve) => setTimeout(resolve, 500));
    }
    return await use({ smtp: `Endpoint=smtp://127.0.0.1:${port('1025')}`, http });
  } finally {
    quiet(containers, ['rm', '-f', id]);
  }
}

async function functionalTests() {
  rmSync(FUNCTIONAL_SKIPPED, { force: true });
  if (!containers) {
    mkdirSync(OUT, { recursive: true });
    writeFileSync(FUNCTIONAL_SKIPPED, noContainers[1]);
    return noContainers;
  }
  const projects = testProjects('.FunctionalTests');
  const results = await withPostgres((server) => withMailpit((mail) => Promise.all(projects.map((project) => {
    const database = `test_${project.replace(/^Bootstrap\.(Modules\.)?/, '').replace(/\.FunctionalTests$/, '').replaceAll('.', '_').toLowerCase()}`;
    return dotnetTest(project, {
      ...process.env,
      BOOTSTRAP_TEST_CONNECTION: `${server};Database=${database}`,
      BOOTSTRAP_TEST_SMTP: mail.smtp,
      BOOTSTRAP_TEST_MAILPIT: mail.http,
    });
  }))));
  return verdict(results.every(Boolean));
}

const SPECS = join(OUT, 'specs');
async function specs() {
  if (!containers) return noContainers;
  rmSync(SPECS, { recursive: true, force: true });
  mkdirSync(SPECS, { recursive: true });
  const formatters = { formatters: { html: { outputFilePath: join(SPECS, 'specs.html') }, message: { outputFilePath: join(SPECS, 'specs.ndjson') } } };
  return withPostgres((server) => withMailpit((mail) => verdict(run('dotnet', [
    'test', '--project', 'tests/Bootstrap.Specs/Bootstrap.Specs.csproj', '--no-build', '-c', 'Release', '--fail-skips', 'on',
    '--results-directory', SPECS, '--report-xunit-junit', '--report-xunit-junit-filename', 'specs.junit.xml',
  ], {
    env: {
      ...process.env,
      BOOTSTRAP_TEST_CONNECTION: `${server};Database=test_specs`,
      BOOTSTRAP_TEST_SMTP: mail.smtp,
      BOOTSTRAP_TEST_MAILPIT: mail.http,
      REQNROLL_FORMATTERS: JSON.stringify(formatters),
    },
  }))));
}

const functionalWasSkipped = () => existsSync(FUNCTIONAL_SKIPPED)
  ? [SKIP, 'the functional tests did not run, so the merged coverage would not be honest']
  : null;

let stage = null;
function stagedTree() {
  if (stage) return stage;
  const files = quiet('git', ['ls-files', '-z', '-co', '--exclude-standard', '--deduplicate'], { cwd: ROOT, maxBuffer: 64 << 20 });
  if (files === null) throw new Error('git ls-files failed');
  stage = mkdtempSync(join(realpathSync.native(tmpdir()), 'bootstrap-verify-'));
  for (const file of files.split('\0').filter(Boolean)) {
    const from = join(ROOT, file);
    if (!existsSync(from) || !statSync(from).isFile()) continue;
    mkdirSync(dirname(join(stage, file)), { recursive: true });
    cpSync(from, join(stage, file));
  }
  return stage;
}

async function scanner(cli, image, args) {
  const tree = stagedTree();
  if (has(cli)) return verdict(run(cli, args('.'), { cwd: tree }));
  if (!containers) return [SKIP, `no ${cli} CLI and no container runtime to run ${image}`];
  return verdict(run(containers, ['run', '--rm', '-v', `${tree}:/src:Z`, '-w', '/src', '--entrypoint', cli, image, ...args('/src')]));
}

const SBOM = join(OUT, 'sbom');
async function sbom() {
  const tree = stagedTree();
  rmSync(SBOM, { recursive: true, force: true });
  mkdirSync(SBOM, { recursive: true });
  const restored = await all(
    () => run('dotnet', ['restore', 'Bootstrap.slnx', '--locked-mode'], { cwd: tree }),
    () => run('pnpm', ['install', '--frozen-lockfile', '--prefer-offline', '--ignore-scripts'], { cwd: tree }),
  );
  if (!restored) return FAIL;
  const args = (dir, out) => ['fs', '--format', 'cyclonedx', '--scanners', 'license', '--include-dev-deps',
    '--skip-dirs', '**/bin', '--skip-dirs', '**/obj', '--quiet', '--output', out, dir];
  let made;
  if (has('trivy')) made = await run('trivy', args('.', join(SBOM, 'sbom.cdx.json')), { cwd: tree });
  else if (containers) {
    const nuget = /global-packages: (.+)/.exec(quiet('dotnet', ['nuget', 'locals', 'global-packages', '--list']) ?? '')?.[1].trim();
    if (!nuget) return FAIL;
    made = await run(containers, ['run', '--rm', '-v', `${tree}:/src:Z`, '-v', `${nuget}:/root/.nuget/packages:ro,z`, '-v', `${SBOM}:/out:Z`,
      '-w', '/src', '--entrypoint', 'trivy', IMAGES.trivy, ...args('/src', '/out/sbom.cdx.json')]);
  } else return [SKIP, `no trivy CLI and no container runtime to run ${IMAGES.trivy}`];
  if (!made) return FAIL;
  return verdict(run('node', ['scripts/check-licenses.mjs', join(SBOM, 'sbom.cdx.json'), '--summary', join(SBOM, 'licenses.json')]));
}

const TIMINGS = join(OUT, 'timings.jsonl');
function recordTiming(id, result, ms) {
  mkdirSync(OUT, { recursive: true });
  appendFileSync(TIMINGS, `${JSON.stringify({ id, result, ms, at: new Date().toISOString() })}\n`);
}

const STEPS = [
  { id: 'install', name: 'pnpm install (frozen lockfile)', description: '`pnpm install --frozen-lockfile`', run: () => verdict(pnpm('install', '--frozen-lockfile')) },

  { id: 'web-lint', name: 'web: lint and format (Biome)', description: 'Biome: lint, format, cognitive complexity at most 15', dependsOn: ['install'], run: () => verdict(web('biome', 'check', '.')) },
  { id: 'web-typecheck', name: 'web: typecheck', description: '`tsc --noEmit`', dependsOn: ['install'], run: () => verdict(web('tsc', '--noEmit', '-p', 'tsconfig.json')) },
  { id: 'web-fsd', name: 'web: FSD layers (Steiger)', description: 'Steiger: FSD layers and public APIs', dependsOn: ['install'], run: () => verdict(web('steiger', './src')) },
  {
    id: 'web-test', name: 'web: tests with a coverage floor (Vitest)', description: 'Vitest with coverage, then the web floor in `quality.config.json`', dependsOn: ['install'],
    run: () => verdict(all(
      () => web('vitest', 'run', '--coverage'),
      () => run('node', ['scripts/check-coverage.mjs', '--web', 'apps/web/coverage/cobertura-coverage.xml']),
    )),
  },
  { id: 'web-build', name: 'web: build (Vite)', description: '`vite build`', dependsOn: ['install'], run: () => verdict(web('vite', 'build')) },
  { id: 'contrast', name: 'design: token contrast matches DESIGN.md, and no colour by hand', description: 'The contrast table in `DESIGN.md` against `tokens.css`, and no hex value, colour function or palette utility under `apps/web/src` outside `tokens.css`', run: () => verdict(run('node', ['scripts/check-contrast.mjs'])) },

  {
    id: 'api-restore', name: 'api: tool restore and restore against the committed lock files (--locked-mode)', description: '`dotnet tool restore` and `dotnet restore` against the committed lock files (`--locked-mode`)',
    run: () => verdict(all(() => dotnet('tool', 'restore'), () => dotnet('restore', 'Bootstrap.slnx', '--locked-mode'))),
  },
  { id: 'nuget', name: 'nuget: feeds cleared and mapped, a lock file per project, every package a library or a build package', description: 'The NuGet feeds are cleared and mapped, every project has a lock file, and every package is a library or a build package (`scripts/check-nuget.mjs`)', run: () => verdict(run('node', ['scripts/check-nuget.mjs'])) },
  { id: 'sonar-rules', name: 'api: Sonar rule list is current', description: '`sonar.globalconfig` is what `scripts/sonar-rules.mjs` writes, and no threshold in `SonarLint.xml` is higher than in the last commit', dependsOn: ['api-restore'], run: () => verdict(run('node', ['scripts/sonar-rules.mjs', '--check'])) },
  {
    id: 'api-build', name: 'api: build (Release, warnings as errors, code style)', description: 'Release build, warnings as errors, code style enforced, curated analyzers', dependsOn: ['api-restore'],
    run: () => verdict(dotnet('build', 'Bootstrap.slnx', '--no-restore', '-c', 'Release',
      '-p:TreatWarningsAsErrors=true', '-p:EnforceCodeStyleInBuild=true')),
  },
  { id: 'test-unit-small', name: 'api: the small unit tests, without a database (Size=medium and Size=large left out)', description: 'The small unit tests, without a database: the projects ending in `.UnitTests`, leaving out the tests marked `Size=medium` or `Size=large`', dependsOn: ['api-build'], run: smallTests },
  {
    id: 'test-unit', name: 'api: unit tests (the database ones on one PostgreSQL container, emptied with Respawn)', description: 'Every unit test with coverage, the database ones against one PostgreSQL container, emptied with Respawn, after `test-unit-small`: coverlet rewrites the assemblies of `bin/` that both run from', dependsOn: ['api-build', 'test-unit-small'],
    run: () => containers
      ? withPostgres((server) => verdict(all(...testProjects('.UnitTests').map((project) =>
        () => dotnetTest(project, { ...process.env, BOOTSTRAP_TEST_CONNECTION: server })))))
      : noContainers,
  },
  {
    id: 'test-architecture', name: 'api: architecture tests', description: 'Architecture tests', dependsOn: ['api-build'],
    run: () => verdict(all(...testProjects('.ArchitectureTests').map((project) =>
      () => dotnet('test', '--project', `tests/${project}/${project}.csproj`, '--no-build', '-c', 'Release')))),
  },
  {
    id: 'test-analyzers', name: 'api: analyzer tests (BOOT001 to BOOT005, OPT001, DDD001, DDD002, CQS002 to CQS013)', description: 'The tests of the repository\'s analyzers, BOOT001 to BOOT005 and the rest', dependsOn: ['api-build'],
    run: () => verdict(all(...testProjects('.Analyzers.Tests').map((project) =>
      () => dotnet('test', '--project', `tests/${project}/${project}.csproj`, '--no-build', '-c', 'Release')))),
  },
  { id: 'test-functional', name: 'api: functional tests (one PostgreSQL and one Mailpit container)', description: 'Every `*.FunctionalTests` project in parallel against one PostgreSQL container (one database each) and one Mailpit container, with coverage', dependsOn: ['api-build'], run: functionalTests },
  { id: 'specs', name: 'specs: the Gherkin scenarios of tests/Bootstrap.Specs (Reqnroll, one PostgreSQL and one Mailpit)', description: 'The Gherkin scenarios of `tests/Bootstrap.Specs` against one PostgreSQL and one Mailpit container of their own. A missing or pending step fails, and so does an `@ignore`d scenario. Reports in `.verify/specs/`', dependsOn: ['api-build'], run: specs },
  {
    id: 'test-chaos', name: 'api: chaos cases against the app Aspire starts (docs/chaos.md)', description: 'The chaos cases of `docs/chaos.md` against the AppHost that Aspire.Hosting.Testing starts, with its own PostgreSQL', dependsOn: ['api-build'],
    run: () => containers
      ? verdict(keepsReleaseOutput(ROOT, () => run('dotnet', ['test', '--project', 'tests/Bootstrap.ChaosTests/Bootstrap.ChaosTests.csproj', '--no-build', '-c', 'Release'], { env: OWN_APPHOST })))
      : noContainers,
  },
  {
    id: 'api-coverage', name: 'api: coverage floors (merged)', description: 'Merges the coverage and checks a floor per assembly', dependsOn: ['test-unit', 'test-functional'],
    run: () => functionalWasSkipped() ?? verdict(all(
      async () => rmSync(dirname(MERGED), { recursive: true, force: true }) ?? true,
      () => dotnet('tool', 'run', 'reportgenerator', `-reports:${COVERAGE}/*/*.cobertura*.xml`,
        `-targetdir:${dirname(MERGED)}`, '-reporttypes:Cobertura'),
      () => run('node', ['scripts/check-coverage.mjs', '--api', MERGED]),
    )),
  },
  {
    id: 'complexity', name: 'api: complexity gate (CC <= 10, CRAP <= 30)', description: 'Every API method: cyclomatic complexity at most 10, CRAP at most 30', dependsOn: ['api-coverage'],
    run: () => functionalWasSkipped() ?? verdict(run('node', ['scripts/check-complexity.mjs', MERGED])),
  },

  { id: 'duplication', name: 'duplication gate (jscpd)', description: 'jscpd: no clone of 10 lines and 70 tokens in `src` or `apps/web/src`', dependsOn: ['install'], run: () => verdict(pnpm('exec', 'jscpd', '-c', '.jscpd.json', 'src', 'apps/web/src')) },
  { id: 'comments', name: 'comments: none without its expiry day (TypeScript, JavaScript, CSS, the analyzers)', description: 'No comment in TypeScript, JavaScript, CSS or the analyzers\' own C# unless it starts with `until YYYY-MM-DD: reason`, at most 90 days ahead; no `#pragma warning disable` there, and no `[SuppressMessage]` without a `Justification` anywhere', run: () => verdict(run('node', ['scripts/check-comments.mjs'])) },
  { id: 'markdown', name: 'Markdown lint', description: 'markdownlint, with one paragraph per line (a term entry of a `GLOSSARY.md` keeps its three lines)', dependsOn: ['install'], run: () => verdict(pnpm('exec', 'markdownlint-cli2')) },
  { id: 'modules-diagram', name: 'module diagram matches the code', description: '`docs/modules.mmd` is what `scripts/modules-diagram.mjs` generates from the projects and `AppHost.cs`', run: () => verdict(run('node', ['scripts/modules-diagram.mjs', '--check'])) },
  {
    id: 'model', name: 'model: docs/model, the LikeC4 model, the event catalog, the contracts and GLOSSARY-MAP.md match the code', description: '`docs/model/`, `docs/architecture/model.c4`, `docs/catalog/`, `docs/contracts/` and `GLOSSARY-MAP.md` are what `scripts/model.mjs` generates from the code and the glossaries, every module has a `GLOSSARY.md`, and the generated files pass `likec4 validate`, the EventCatalog linter and the JSON Schemas of OpenAPI and AsyncAPI', dependsOn: ['api-build', 'install'],
    run: () => verdict(run('node', ['scripts/model.mjs', '--check', '--no-build'])),
  },
  { id: 'glossary', name: 'glossaries: the terms of each GLOSSARY.md in the code, and the domain types in the glossary (report only)', description: 'Report only: the terms of each `GLOSSARY.md` in the code, and the domain types in the glossary', mode: 'report', run: () => verdict(run('node', ['scripts/check-glossary.mjs', '--report'])) },
  { id: 'flags', name: 'feature flags: each release flag has a remove-by day, and none is past it', description: 'A release flag without a remove-by day, or a flag past its day, fails (`scripts/check-flags.mjs`)', run: () => verdict(run('node', ['scripts/check-flags.mjs'])) },
  { id: 'module-coupling', name: 'modules: commits that touch more than one module (report only)', description: 'Report only: the share of the commits on `main` that touch each module and another one too', mode: 'report', run: () => verdict(run('node', ['scripts/check-module-coupling.mjs'])) },
  { id: 'decisions', name: 'decisions: frontmatter, enforcing steps and scopes', description: 'Every decision in `docs/decisions/` has valid frontmatter: its id and date match the file name, its title is the H1, every step in `enforced-by` exists (or `unenforced-reason` says why none does), every `scope` glob matches a tracked file, and `supersedes` and `superseded-by` agree (`scripts/check-decisions.mjs`); an accepted decision cites only steps that exist, resources the AppHost declares and the pinned version of a package, and names SQL Server only if it supersedes another (`scripts/facts.mjs`)', run: () => verdict(run('node', ['scripts/check-decisions.mjs'])) },
  { id: 'practices', name: 'practices: a sheet per accepted decision, with its parts and the rules, steps and decisions it cites', description: 'A sheet in `docs/practices/` per accepted decision, with its parts and the rules, steps and decisions it cites (`scripts/check-practices.mjs`), and the same facts as an accepted decision (`scripts/facts.mjs`)', run: () => verdict(run('node', ['scripts/check-practices.mjs'])) },
  { id: 'loop-lint', name: 'loop: flow, schemas and workflow files lint', description: 'The loop\'s own files: yamllint, `conductor validate`, the done schema and its examples (check-jsonschema), shellcheck, actionlint and zizmor', run: () => exitStep('node', ['scripts/lint-loop.mjs'], 3, 'a loop linter is not on the PATH: run mise install') },
  {
    id: 'loop-test', name: 'tests of the scripts (node --test over scripts/**/*.test.mjs)', description: '`node --test` over every `scripts/**/*.test.mjs`: the loop, the change checks, the decisions, practices and facts checks, the comments, the model views, the coupling report, the flags, the glossaries, health, nuget, public-ready, the Release output, the site and the licence check, with fixture repositories, reports and a fixture model',
    run: () => has('check-jsonschema') ? verdict(run('node', ['--test', 'scripts/**/*.test.mjs'])) : [SKIP, 'no check-jsonschema on the PATH: run mise install'],
  },
  {
    id: 'change-checks', name: 'change: no test lost or skipped against the base', description: 'No test lost by name, and no skip or `.only` added, against the merge base',
    run: () => exitStep('node', ['scripts/check-change.mjs', '--base', changeBase(), '--only', 'tests-lost-or-skipped'], 2, 'check-change could not read the change against its base'),
  },
  { id: 'agent-text', name: 'agent text: cited paths, steps and rules exist, within its byte budget', description: 'The paths, steps and analyzer rules that `AGENTS.md` and the root docs cite exist, and each stays within its byte budget (`agentText` in `quality.config.json`), which only shrinks (`scripts/check-agent-text.mjs`)', run: () => verdict(run('node', ['scripts/check-agent-text.mjs'])) },
  { id: 'agent-settings', name: 'agent settings: what judges a change and what cannot be undone are denied, and the Stop hook runs the checks', description: '`.claude/settings.json` denies an edit to every file that judges a change (`PROTECTED` in `scripts/loop/publish.mjs`) and the git and gh commands that cannot be undone, and its Stop hook runs `scripts/agent/stop.mjs` (`scripts/check-agent-settings.mjs`)', run: () => verdict(run('node', ['scripts/check-agent-settings.mjs'])) },
  { id: 'pr-template', name: 'pull request template sections', description: '`.github/pull_request_template.md` keeps Summary, Evidence (with a "Not run" list) and Merge Danger (door and what a bad merge breaks)', run: () => verdict(run('node', ['scripts/check-pr-template.mjs'])) },

  { id: 'slopwatch', name: 'anti-slop: .NET shortcuts (slopwatch, empty baseline)', description: 'dotnet-slopwatch over the C# and MSBuild files, with an empty baseline', dependsOn: ['api-restore'], run: slopwatch },
  { id: 'aislop', name: 'anti-slop: ai-slop patterns (aislop)', description: 'aislop\'s `ai-slop` engine over the repository (`.aislop/config.yml`)', run: () => npx([NPX.aislop, 'ci', '.', '--human'], { env: NO_TELEMETRY }) },
  { id: 'prose', name: 'anti-slop: prose in the docs (Vale, ai-tells)', description: 'Vale with vale-ai-tells over the Markdown docs (`.vale.ini`)', run: prose },
  { id: 'slopcheck', name: 'anti-slop: package names in docs and config (slopcheck)', description: 'Every package that a doc or config installs exists on npm', run: () => npx([NPX.slopcheck, ...tracked('*.md', '*.yml', '*.yaml', '*.json', ':!pnpm-lock.yaml')]) },
  {
    id: 'ai-guard', name: 'anti-slop: web code patterns (ai-guard)', description: 'eslint-plugin-ai-guard\'s CLI over `apps/web`, failing on high',
    run: () => npx([...NPX.aiGuard.flatMap((pkg) => ['-p', pkg]), 'ai-guard', 'run', '--fail-on', 'high'], { cwd: join(stagedTree(), 'apps/web') }),
  },
  {
    id: 'mutation-api', name: 'mutation testing (Stryker.NET on Todos, the outbox, Notifications and Flags)', description: 'Stryker.NET on the Todos domain, the outbox in BuildingBlocks, the Notifications domain and handler, and the Flags domain, its view and its definitions provider (`tests/Bootstrap.UnitTests/stryker-*.json`), one after the other, each with its break threshold, as many mutants at once as the machine has cores, built in a configuration of their own (`Mutation`) so they never write the Release output other steps run from', dependsOn: ['test-unit'],
    run: () => containers ? verdict(all(...Object.entries(STRYKER_NET).map(([out, config]) => strykerNet(config, out)))) : noContainers,
  },
  { id: 'mutation-web', name: 'mutation testing (StrykerJS on the web)', description: 'StrykerJS on the web (`apps/web/stryker.config.json`), with its break threshold, after `web-test` and alongside the API steps', dependsOn: ['web-test'], run: () => verdict(strykerJs()) },

  { id: 'e2e', name: 'e2e: Playwright and axe against the app Aspire starts, the web built by web-build', description: 'Playwright and axe (`apps/web/e2e/`) against the AppHost that `tests/Bootstrap.EndToEnd.Host` starts and stops', dependsOn: ['install', 'api-build', 'web-build'], run: e2e },

  {
    id: 'health', name: 'project health against health-baseline.json (scripts/health.mjs)', description: 'Every signal of `scripts/health.mjs` against its floor in `health-baseline.json`, which only tightens; writes `docs/health/health.json` and the board',
    dependsOn: ['install', 'api-restore', 'web-test', 'api-coverage', 'complexity', 'duplication', 'mutation-api', 'mutation-web'],
    run: () => exitStep('node', ['scripts/health.mjs'], 3, 'a signal with a floor could not be measured; its reason is in the list above'),
  },

  {
    id: 'semgrep', name: 'security: Semgrep', description: 'Semgrep over the code with the default, C#, TypeScript and React rules; the CLI when installed (`mise install`), else its container',
    run: () => scanner('semgrep', IMAGES.semgrep, (dir) => ['scan', '--error', '--metrics=off', '--disable-version-check',
      '--config', 'p/default', '--config', 'p/csharp', '--config', 'p/typescript', '--config', 'p/react', dir]),
  },
  {
    id: 'gitleaks', name: 'security: secrets (gitleaks)', description: 'gitleaks over the working tree for secrets; the CLI when installed (`mise install`), else its container',
    run: () => scanner('gitleaks', IMAGES.gitleaks, (dir) => ['dir', dir, '--no-banner', '--redact']),
  },
  {
    id: 'trivy', name: 'security: dependencies and misconfiguration (Trivy)', description: 'Trivy over the dependencies, the misconfiguration and the secrets, failing on high and critical; the CLI when installed (`mise install`), else its container',
    run: () => scanner('trivy', IMAGES.trivy, (dir) => ['fs', '--scanners', 'vuln,misconfig,secret', '--severity', 'HIGH,CRITICAL',
      '--exit-code', '1', '--quiet', dir]),
  },
  {
    id: 'sbom', name: 'supply chain: CycloneDX SBOM and licences against license-policy.json (Trivy)', description: 'Trivy writes a CycloneDX SBOM of every NuGet and npm package to `.verify/sbom/`, and `scripts/check-licenses.mjs` checks each licence against `license-policy.json`: permissive or MPL-2.0, or an exception with its reason', dependsOn: ['install', 'api-restore'],
    run: sbom,
  },
  {
    id: 'public-ready', name: 'public-ready: license, names, identities and secrets in the whole git history', description: 'A license, a README line about it, none of the names of `scripts/public-ready/config.json` in the tree, its paths or the commit messages, and gitleaks over every commit of every ref',
    run: () => exitStep('node', ['scripts/check-public-ready.mjs', '--identities'], 3, 'no gitleaks CLI and no container runtime to run its image'),
  },
];

const COMMIT_STAGE = new Set(['install', 'web-lint', 'web-typecheck', 'web-fsd', 'web-test', 'web-build', 'contrast', 'api-restore', 'nuget',
  'sonar-rules', 'api-build', 'test-unit-small', 'test-architecture', 'test-analyzers', 'duplication', 'comments', 'markdown',
  'modules-diagram', 'flags', 'glossary', 'module-coupling', 'decisions', 'practices', 'loop-lint', 'loop-test', 'change-checks', 'pr-template', 'agent-text', 'agent-settings',
  'slopwatch', 'prose', 'slopcheck', 'ai-guard', 'gitleaks']);

for (const step of STEPS) {
  step.dependsOn ??= [];
  step.mode ??= 'blocking';
  step.stage = COMMIT_STAGE.has(step.id) ? 'commit' : 'acceptance';
  if (!step.description) throw new Error(`verify.mjs: the step ${step.id} has no description; --list shows it`);
}
for (const step of STEPS.filter((s) => s.stage === 'commit'))
  for (const id of step.dependsOn)
    if (!COMMIT_STAGE.has(id)) throw new Error(`verify.mjs: the commit-stage step ${step.id} depends on ${id}, which is in the acceptance stage`);

const argv = process.argv.slice(2);

if (argv.includes('--list')) {
  console.log(JSON.stringify(STEPS.map(({ id, name, description, dependsOn, mode, stage }) => ({ id, name, description, dependsOn, mode, stage }))));
  process.exit(0);
}

const inCi = Boolean(process.env.CI);

async function runStep(step) {
  try {
    const result = await step.run();
    const [verdictOf, note] = Array.isArray(result) ? result : [result, ''];
    return verdictOf === SKIP && inCi ? [FAIL, `SKIP is a failure in CI: ${note}`] : [verdictOf, note];
  } catch (error) {
    return [FAIL, error.message];
  } finally {
    if (stage) rmSync(stage, { recursive: true, force: true });
    stage = null;
  }
}

const stepAt = argv.indexOf('--step');
if (stepAt >= 0) {
  const step = STEPS.find((s) => s.id === argv[stepAt + 1]);
  if (!step) {
    console.error(`verify.mjs: no step "${argv[stepAt + 1]}". Steps: ${STEPS.map((s) => s.id).join(', ')}`);
    process.exit(2);
  }
  const t0 = Date.now();
  const [result, note] = await runStep(step);
  recordTiming(step.id, result, Date.now() - t0);
  console.log(`${result}  ${step.name}${note ? `  (${note})` : ''}`);
  process.exit(result === FAIL ? 1 : 0);
}

if (argv.length) {
  console.error('usage: node scripts/verify.mjs [--list | --step <id>]');
  process.exit(2);
}

const seconds = (ms) => `${(ms / 1000).toFixed(1)}s`;
const results = new Map();
const started = Date.now();
for (const step of STEPS) {
  const blocked = step.dependsOn.find((id) => results.get(id)?.result === FAIL);
  if (blocked) {
    results.set(step.id, { result: SKIP, note: `${blocked} failed`, ms: 0 });
    continue;
  }
  console.log(`\n== ${step.name}`);
  const t0 = Date.now();
  const [result, note] = await runStep(step);
  results.set(step.id, { result, note, ms: Date.now() - t0 });
  recordTiming(step.id, result, results.get(step.id).ms);
}

console.log(`\n== summary (${seconds(Date.now() - started)})`);
const width = Math.max(...STEPS.map((s) => s.name.length));
for (const step of STEPS) {
  const { result, note, ms } = results.get(step.id);
  console.log(`  ${result}  ${step.name.padEnd(width)}  ${seconds(ms).padStart(7)}${note ? `  ${note}` : ''}`);
}
process.exit([...results.values()].some((r) => r.result === FAIL) ? 1 : 0);
