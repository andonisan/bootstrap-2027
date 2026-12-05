#!/usr/bin/env node
// Every check of the repository, as named steps. `aspire do ci` runs them in parallel through the
// AppHost's CiPipeline.cs, which reads --list and runs each one with --step.
//
//   node scripts/verify.mjs               run every step here, in dependency order, and print a summary
//   node scripts/verify.mjs --list        the steps and their dependencies, as JSON
//   node scripts/verify.mjs --step <id>   one step; exit 1 if it fails
//
// A step that cannot run here prints SKIP and the reason; it never passes silently. With CI set, a SKIP fails.
import { spawn, spawnSync } from 'node:child_process';
import { randomBytes } from 'node:crypto';
import { cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, realpathSync, rmSync, statSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const ROOT = fileURLToPath(new URL('..', import.meta.url));
const OUT = join(ROOT, '.verify');
const COVERAGE = join(OUT, 'coverage');
const MERGED = join(COVERAGE, 'merged/Cobertura.xml');
const FUNCTIONAL_SKIPPED = join(OUT, 'functional-skipped');
const SQL_IMAGE = 'mcr.microsoft.com/mssql/server:2022-CU27-ubuntu-22.04';
const IMAGES = {
  semgrep: 'docker.io/semgrep/semgrep:1.188.0',
  gitleaks: 'docker.io/zricethezav/gitleaks:v8.30.1',
  trivy: 'docker.io/aquasec/trivy:0.77.0',
  vale: 'docker.io/jdkato/vale:v3.29.0',
};
// Anti-slop tools that run through npx, pinned. Each was at least a week old when pinned, except
// aislop (see docs/decisions/2026-12-05-anti-slop-layer.md).
const NPX = {
  aislop: 'aislop@0.24.0',
  slopcheck: 'slopcheck@0.2.0',
  aiGuard: ['eslint-plugin-ai-guard@1.4.7', '@typescript-eslint/parser@8.74.0', 'typescript@6.0.3', 'eslint@10.15.0'],
};
const NO_TELEMETRY = { ...process.env, DO_NOT_TRACK: '1', AISLOP_NO_TELEMETRY: '1' };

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

const PROSE = () => tracked('*.md', ':!src/Bootstrap.Analyzers/AnalyzerReleases.*.md', ':!docs/decisions/2026-12-05-start-from-scratch.md');

async function prose() {
  const files = PROSE();
  if (has('vale')) return verdict(all(() => run('vale', ['sync']), () => run('vale', ['--output=line', ...files])));
  if (!containers) return [SKIP, `no vale CLI and no container runtime to run ${IMAGES.vale}`];
  const vale = (...args) => run(containers, ['run', '--rm', '-v', `${ROOT}:/src:Z`, '-w', '/src', IMAGES.vale, ...args]);
  return verdict(all(() => vale('sync'), () => vale('--output=line', ...files)));
}

async function slopwatch() {
  const baseline = JSON.parse(readFileSync(join(ROOT, '.slopwatch/baseline.json'), 'utf8'));
  if (baseline.entries.length) {
    console.error(`.slopwatch/baseline.json has ${baseline.entries.length} entries: fix them instead of accepting them`);
    return FAIL;
  }
  return verdict(dotnet('tool', 'run', 'slopwatch', '--', 'analyze', '--fail-on', 'warning'));
}

const APPHOST = 'src/Bootstrap.AppHost/Bootstrap.AppHost.csproj';
const aspire = (...args) => quiet('aspire', [...args, '--apphost', APPHOST, '--nologo', '--non-interactive'], { cwd: ROOT, timeout: 600_000 });

function webUrl() {
  const described = aspire('describe', 'web', '--format', 'Json');
  const web = described && JSON.parse(described).resources?.find((r) => r.displayName === 'web' && r.healthStatus === 'Healthy');
  return web?.urls?.find((u) => u.name === 'http')?.url ?? null;
}

// Playwright against the app that Aspire started: the one already running (`aspire start`), else an
// isolated one with random ports that this step starts and stops.
async function e2e() {
  if (!has('aspire')) return [SKIP, 'no aspire CLI to start the app'];
  if (!containers) return noContainers;
  let started = null;
  let url = webUrl();
  try {
    if (!url) {
      const out = aspire('start', '--isolated', '--format', 'Json');
      started = out && JSON.parse(out.slice(out.indexOf('{'))).appHostPid;
      if (!started) throw new Error('aspire start did not start the AppHost');
      for (const resource of ['api', 'web']) {
        if (aspire('wait', resource, '--timeout', '300') === null) throw new Error(`${resource} did not become healthy`);
      }
      url = webUrl();
      if (!url) throw new Error('no URL for the web resource');
    }
    console.log(`e2e against ${url}${started ? ` (isolated AppHost, pid ${started})` : ' (the running AppHost)'}`);
    return await verdict(all(
      () => web('playwright', 'install', 'chromium'),
      () => run('pnpm', ['--filter', '@bootstrap/web', 'exec', 'playwright', 'test'], { env: { ...process.env, E2E_BASE_URL: url } }),
    ));
  } finally {
    if (started) aspire('stop', '--pid', String(started));
  }
}

const strykerNet = () => run('dotnet', ['tool', 'run', 'dotnet-stryker', '--', '-f', 'stryker-config.json', '-O', join(OUT, 'stryker/api')],
  { cwd: join(ROOT, 'tests/Bootstrap.UnitTests') });
const strykerJs = () => web('stryker', 'run');

function testProjects(suffix) {
  return readdirSync(join(ROOT, 'tests'))
    .filter((name) => name.endsWith(suffix) && existsSync(join(ROOT, 'tests', name, `${name}.csproj`)))
    .sort();
}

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

async function withSqlServer(use) {
  const password = `Aa1!${randomBytes(12).toString('hex')}`;
  const id = quiet(containers, ['run', '-d', '--rm', '-e', 'ACCEPT_EULA=Y', '-e', `MSSQL_SA_PASSWORD=${password}`,
    '-p', '127.0.0.1::1433', SQL_IMAGE])?.trim();
  if (!id) throw new Error(`${containers} could not start ${SQL_IMAGE}`);
  try {
    const port = quiet(containers, ['port', id, '1433'])?.trim().split('\n')[0].split(':').pop();
    const until = Date.now() + 120_000;
    const sqlcmd = ['exec', id, '/opt/mssql-tools18/bin/sqlcmd', '-C', '-S', 'localhost', '-U', 'sa', '-P', password, '-Q', 'SELECT 1'];
    while (quiet(containers, sqlcmd, { timeout: 15_000 }) === null) {
      if (Date.now() > until) throw new Error('SQL Server did not answer within 2 minutes');
      await new Promise((resolve) => setTimeout(resolve, 2000));
    }
    return await use(`Server=127.0.0.1,${port};User Id=sa;Password=${password};TrustServerCertificate=true;Encrypt=false`);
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
  const results = await withSqlServer((server) => Promise.all(projects.map((project) => {
    const database = `test_${project.replace(/^Bootstrap\.(Modules\.)?/, '').replace(/\.FunctionalTests$/, '').replaceAll('.', '_').toLowerCase()}`;
    return dotnetTest(project, { ...process.env, BOOTSTRAP_TEST_CONNECTION: `${server};Initial Catalog=${database}` });
  })));
  return verdict(results.every(Boolean));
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

const STEPS = [
  { id: 'install', name: 'pnpm install (frozen lockfile)', run: () => verdict(pnpm('install', '--frozen-lockfile')) },

  { id: 'web-lint', name: 'web: lint and format (Biome)', dependsOn: ['install'], run: () => verdict(web('biome', 'check', '.')) },
  { id: 'web-typecheck', name: 'web: typecheck', dependsOn: ['install'], run: () => verdict(web('tsc', '--noEmit', '-p', 'tsconfig.json')) },
  { id: 'web-fsd', name: 'web: FSD layers (Steiger)', dependsOn: ['install'], run: () => verdict(web('steiger', './src')) },
  {
    id: 'web-test', name: 'web: tests with a coverage floor (Vitest)', dependsOn: ['install'],
    run: () => verdict(all(
      () => web('vitest', 'run', '--coverage'),
      () => run('node', ['scripts/check-coverage.mjs', '--web', 'apps/web/coverage/cobertura-coverage.xml']),
    )),
  },
  { id: 'web-build', name: 'web: build (Vite)', dependsOn: ['install'], run: () => verdict(web('vite', 'build')) },
  { id: 'contrast', name: 'design: token contrast matches DESIGN.md', run: () => verdict(run('node', ['scripts/check-contrast.mjs'])) },

  {
    id: 'api-restore', name: 'api: tool restore and restore',
    run: () => verdict(all(() => dotnet('tool', 'restore'), () => dotnet('restore', 'Bootstrap.slnx'))),
  },
  { id: 'sonar-rules', name: 'api: Sonar rule list is current', dependsOn: ['api-restore'], run: () => verdict(run('node', ['scripts/sonar-rules.mjs', '--check'])) },
  {
    id: 'api-build', name: 'api: build (Release, warnings as errors, code style)', dependsOn: ['api-restore'],
    run: () => verdict(dotnet('build', 'Bootstrap.slnx', '--no-restore', '-c', 'Release',
      '-p:TreatWarningsAsErrors=true', '-p:EnforceCodeStyleInBuild=true')),
  },
  {
    id: 'test-unit', name: 'api: unit tests', dependsOn: ['api-build'],
    run: () => verdict(all(...testProjects('.UnitTests').map((project) => () => dotnetTest(project)))),
  },
  {
    id: 'test-architecture', name: 'api: architecture tests', dependsOn: ['api-build'],
    run: () => verdict(all(...testProjects('.ArchitectureTests').map((project) =>
      () => dotnet('test', '--project', `tests/${project}/${project}.csproj`, '--no-build', '-c', 'Release')))),
  },
  {
    id: 'test-analyzers', name: 'api: analyzer tests (BOOT001, BOOT002)', dependsOn: ['api-build'],
    run: () => verdict(all(...testProjects('.Analyzers.Tests').map((project) =>
      () => dotnet('test', '--project', `tests/${project}/${project}.csproj`, '--no-build', '-c', 'Release')))),
  },
  { id: 'test-functional', name: 'api: functional tests (one SQL Server container)', dependsOn: ['api-build'], run: functionalTests },
  {
    id: 'api-coverage', name: 'api: coverage floors (merged)', dependsOn: ['test-unit', 'test-functional'],
    run: () => functionalWasSkipped() ?? verdict(all(
      async () => rmSync(dirname(MERGED), { recursive: true, force: true }) ?? true,
      () => dotnet('tool', 'run', 'reportgenerator', `-reports:${COVERAGE}/*/*.cobertura*.xml`,
        `-targetdir:${dirname(MERGED)}`, '-reporttypes:Cobertura'),
      () => run('node', ['scripts/check-coverage.mjs', '--api', MERGED]),
    )),
  },
  {
    id: 'complexity', name: 'api: complexity gate (CC <= 15, CRAP <= 30)', dependsOn: ['api-coverage'],
    run: () => functionalWasSkipped() ?? verdict(run('node', ['scripts/check-complexity.mjs', MERGED])),
  },

  { id: 'duplication', name: 'duplication gate (jscpd)', dependsOn: ['install'], run: () => verdict(pnpm('exec', 'jscpd', '-c', '.jscpd.json', 'src', 'apps/web/src')) },
  { id: 'comments', name: 'comment budget on the diff', run: () => verdict(run('node', ['scripts/check-comments.mjs'])) },
  { id: 'markdown', name: 'Markdown lint', dependsOn: ['install'], run: () => verdict(pnpm('exec', 'markdownlint-cli2')) },
  { id: 'modules-diagram', name: 'module diagram matches the code', run: () => verdict(run('node', ['scripts/modules-diagram.mjs', '--check'])) },
  { id: 'pr-template', name: 'pull request template sections', run: () => verdict(run('node', ['scripts/check-pr-template.mjs'])) },

  { id: 'slopwatch', name: 'anti-slop: .NET shortcuts (slopwatch, empty baseline)', dependsOn: ['api-restore'], run: slopwatch },
  { id: 'aislop', name: 'anti-slop: ai-slop patterns (aislop)', run: () => npx([NPX.aislop, 'ci', '.', '--human'], { env: NO_TELEMETRY }) },
  { id: 'prose', name: 'anti-slop: prose in the docs (Vale, ai-tells)', run: prose },
  { id: 'slopcheck', name: 'anti-slop: package names in docs and config (slopcheck)', run: () => npx([NPX.slopcheck, ...tracked('*.md', '*.yml', '*.yaml', '*.json', ':!pnpm-lock.yaml')]) },
  {
    id: 'ai-guard', name: 'anti-slop: web code patterns (ai-guard)',
    run: () => npx([...NPX.aiGuard.flatMap((pkg) => ['-p', pkg]), 'ai-guard', 'run', '--fail-on', 'high'], { cwd: join(ROOT, 'apps/web') }),
  },
  {
    id: 'mutation', name: 'mutation testing (Stryker.NET on Todos, StrykerJS on the web)',
    dependsOn: ['web-test', 'test-unit', 'test-architecture', 'test-analyzers', 'test-functional', 'api-coverage'],
    run: () => verdict(all(strykerNet, strykerJs)),
  },

  { id: 'e2e', name: 'e2e: Playwright and axe against the app Aspire starts', dependsOn: ['install', 'api-build'], run: e2e },

  {
    id: 'semgrep', name: 'security: Semgrep',
    run: () => scanner('semgrep', IMAGES.semgrep, (dir) => ['scan', '--error', '--metrics=off', '--disable-version-check',
      '--config', 'p/default', '--config', 'p/csharp', '--config', 'p/typescript', '--config', 'p/react', dir]),
  },
  {
    id: 'gitleaks', name: 'security: secrets (gitleaks)',
    run: () => scanner('gitleaks', IMAGES.gitleaks, (dir) => ['dir', dir, '--no-banner', '--redact']),
  },
  {
    id: 'trivy', name: 'security: dependencies and misconfiguration (Trivy)',
    run: () => scanner('trivy', IMAGES.trivy, (dir) => ['fs', '--scanners', 'vuln,misconfig,secret', '--severity', 'HIGH,CRITICAL',
      '--exit-code', '1', '--quiet', dir]),
  },
];

for (const step of STEPS) step.dependsOn ??= [];

const argv = process.argv.slice(2);

if (argv.includes('--list')) {
  console.log(JSON.stringify(STEPS.map(({ id, name, dependsOn }) => ({ id, name, dependsOn }))));
  process.exit(0);
}

// In CI (the CI variable is set) a step that cannot run fails: CI has to provide what every step needs.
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
  const [result, note] = await runStep(step);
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
}

console.log(`\n== summary (${seconds(Date.now() - started)})`);
const width = Math.max(...STEPS.map((s) => s.name.length));
for (const step of STEPS) {
  const { result, note, ms } = results.get(step.id);
  console.log(`  ${result}  ${step.name.padEnd(width)}  ${seconds(ms).padStart(7)}${note ? `  ${note}` : ''}`);
}
process.exit([...results.values()].some((r) => r.result === FAIL) ? 1 : 0);
