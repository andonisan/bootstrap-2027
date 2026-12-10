#!/usr/bin/env node
import { spawn, spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readFileSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join, resolve } from 'node:path';
import { aiShare, aiSignals } from './health/ai.mjs';
import { renderBoard } from './health/board.mjs';
import { dora, readHistory } from './health/dora.mjs';
import { modes } from './health/modes.mjs';
import { branches, commitStage, flakiness } from './health/pipeline.mjs';
import * as parse from './health/parsers.mjs';
import { evaluate, exitCode, loosened, raise } from './health/ratchet.mjs';
import { committedVersions } from './change/base.mjs';
import { isTest, testsIn } from './change/inventory.mjs';
import { CC_MAX, CC_TARGET, CRAP_MAX } from './check-complexity.mjs';

const HELP = `The project's health, measured from real commands and reports, against the floors in health-baseline.json.

  node scripts/health.mjs              measure, compare, write docs/health/health.json and docs/health/index.html
  node scripts/health.mjs --raise      also move each floor to what was measured when it is better, never looser
  --artifacts <dir>   read .verify/ and apps/web/coverage/ from another checkout (default: this one)
  --out <dir>         where the JSON and the board go (default: docs/health)

Exit 1 when a signal got worse, has no floor, or the baseline (floors or expected modes) is looser than in HEAD
or in the base of the change (BASE_REF, else the merge base with origin/main).
Exit 3 when a signal with a floor could not be measured (the step prints SKIP, which CI turns into a failure).`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

const ROOT = resolve(import.meta.dirname, '..');
const BASELINE = 'health-baseline.json';
const AISLOP = 'aislop@0.24.0';

function options(argv) {
  const opts = { raise: false, artifacts: ROOT, out: join(ROOT, 'docs/health') };
  for (let i = 0; i < argv.length; i += 1) {
    if (argv[i] === '--raise') opts.raise = true;
    else if (['--artifacts', '--out'].includes(argv[i]) && argv[i + 1]) opts[argv[i].slice(2)] = resolve(argv[++i]);
    else throw new Error(`unknown or incomplete option ${argv[i]}`);
  }
  return opts;
}

const exec = (cmd, args, { cwd = ROOT, env = process.env } = {}) => new Promise((done) => {
  const child = spawn(cmd, args, { cwd, env: { ...env, FORCE_COLOR: '0', NO_COLOR: '1' } });
  let stdout = '';
  let stderr = '';
  child.stdout.on('data', (chunk) => { stdout += chunk; });
  child.stderr.on('data', (chunk) => { stderr += chunk; });
  child.on('error', (error) => done({ status: null, stdout, stderr: error.message, missing: error.code === 'ENOENT' }));
  child.on('close', (status) => done({ status, stdout, stderr }));
});
const gitOut = (...args) => {
  const r = spawnSync('git', args, { cwd: ROOT, encoding: 'utf8', maxBuffer: 64 << 20 });
  return r.status === 0 ? r.stdout : null;
};
const tracked = (...patterns) => (gitOut('ls-files', '-z', '-co', '--exclude-standard', '--deduplicate', '--', ...patterns) ?? '')
  .split('\0').filter((f) => f && existsSync(join(ROOT, f)));
const firstLine = (text) => text.trim().split('\n').find((l) => l.trim())?.trim().slice(0, 200) ?? 'no output';

const make = (group, id, name, unit, direction, source) => ({
  measured: (value, detail = '') => ({ id, group, name, unit, direction, source, value, detail }),
  skipped: (reason) => ({ id, group, name, unit, direction, source, value: null, detail: '', skip: reason }),
});

async function probe(signals, measure) {
  try {
    return await measure();
  } catch (error) {
    return signals.map((s) => s.skipped(firstLine(String(error.message))));
  }
}

function coverage(opts, baseline) {
  const merged = join(opts.artifacts, '.verify/coverage/merged/Cobertura.xml');
  const web = join(opts.artifacts, 'apps/web/coverage/cobertura-coverage.xml');
  const api = (name) => make('coverage', `coverage.api.${name}`, `Coverage ${name}`, '%', 'min', '.verify/coverage/merged/Cobertura.xml (api-coverage)');
  const webSignal = make('coverage', 'coverage.web', 'Coverage web', '%', 'min', 'apps/web/coverage/cobertura-coverage.xml (web-test)');
  const signals = [];
  if (existsSync(merged)) signals.push(...Object.entries(parse.coberturaPackages(readFileSync(merged, 'utf8'))).map(([name, rate]) => api(name).measured(rate)));
  else {
    const known = Object.keys(baseline.floors ?? {}).filter((id) => id.startsWith('coverage.api.')).map((id) => id.slice('coverage.api.'.length));
    signals.push(...(known.length ? known : ['*']).map((name) => api(name).skipped('no merged coverage: run the api-coverage step')));
  }
  signals.push(existsSync(web) ? webSignal.measured(parse.coberturaTotal(readFileSync(web, 'utf8'))) : webSignal.skipped('no web coverage: run the web-test step'));
  return signals;
}

const MUTATION = [
  ['todos', 'Todos domain', '.verify/stryker/api/reports/mutation-report.json', 'mutation-api'],
  ['messaging', 'Outbox (BuildingBlocks)', '.verify/stryker/messaging/reports/mutation-report.json', 'mutation-api'],
  ['notifications', 'Notifications', '.verify/stryker/notifications/reports/mutation-report.json', 'mutation-api'],
  ['flags', 'Flags', '.verify/stryker/flags/reports/mutation-report.json', 'mutation-api'],
  ['web', 'Web', '.verify/stryker/web-incremental.json', 'mutation-web'],
];
const mutation = (opts) => MUTATION.map(([key, label, file, step]) => {
  const s = make('mutation', `mutation.${key}`, `Mutation score ${label}`, '%', 'min', `${file} (mutation)`);
  const path = join(opts.artifacts, file);
  if (!existsSync(path)) return s.skipped(`no ${file}: run the ${step} step`);
  const r = parse.mutationScore(readFileSync(path, 'utf8'));
  return s.measured(r.score, `${r.detected} detected, ${r.survived} survived, ${r.noCoverage} without coverage`);
});

function complexity(opts) {
  const s = make('code', 'complexity.offenders', `Methods over CC ${CC_MAX} or CRAP ${CRAP_MAX}`, '', 'max', 'check-complexity.mjs over the merged Cobertura');
  const merged = join(opts.artifacts, '.verify/coverage/merged/Cobertura.xml');
  const target = make('code', 'complexity.over-target', `Methods over CC ${CC_TARGET}, the target the gate moves towards`, '', 'max', 'check-complexity.mjs over the merged Cobertura');
  if (!existsSync(merged)) return [s, target].map((signal) => signal.skipped('no merged coverage: run the api-coverage step'));
  const r = parse.complexityOffenders(readFileSync(merged, 'utf8'));
  return [s.measured(r.offenders, `${r.methods} methods; worst: ${r.worst.join(', ')}`), target.measured(r.overTarget, `${r.methods} methods`)];
}

const duplicationSignal = make('code', 'duplication.percentage', 'Duplicated lines', '%', 'max', 'jscpd (.jscpd.json) over src and apps/web/src');
const duplication = () => probe([duplicationSignal], async () => {
  const dir = mkdtempSync(join(tmpdir(), 'health-jscpd-'));
  try {
    const r = await exec('pnpm', ['exec', 'jscpd', '-c', '.jscpd.json', '--reporters', 'json', '--output', dir, '--silent', 'src', 'apps/web/src']);
    if (!existsSync(join(dir, 'jscpd-report.json'))) throw new Error(`jscpd: ${firstLine(r.stderr || r.stdout)}`);
    const d = parse.duplication(readFileSync(join(dir, 'jscpd-report.json'), 'utf8'));
    return [duplicationSignal.measured(d.percentage, `${d.clones} clones in ${d.lines} lines`)];
  } finally {
    rmSync(dir, { recursive: true, force: true });
  }
});

const GENERATED = /(\/Migrations\/|\.g\.cs$|\.gen\.ts$)/;
function comments() {
  const s = make('code', 'comments.ratio', 'Comment lines per 100 code lines', '%', 'max', 'tracked .cs, .ts, .tsx, .mjs, .js and .css files');
  let total = { comments: 0, code: 0 };
  for (const file of tracked('*.cs', '*.ts', '*.tsx', '*.mjs', '*.js', '*.css').filter((f) => !GENERATED.test(f) && !f.includes('/fixtures/'))) {
    const c = parse.commentLines(readFileSync(join(ROOT, file), 'utf8'));
    total = { comments: total.comments + c.comments, code: total.code + c.code };
  }
  return [s.measured(parse.round((total.comments / total.code) * 100), `${total.comments} comment lines, ${total.code} code lines`)];
}

const expiringSignal = make('code', 'comments.expiring', 'Comments with an expiry day (TypeScript, JavaScript, CSS)', '', 'max', 'scripts/check-comments.mjs');
const expiring = () => probe([expiringSignal], async () => {
  const r = await exec('node', ['scripts/check-comments.mjs']);
  const c = parse.commentCount(r.stdout);
  return [expiringSignal.measured(c.expiring, `${c.expiring} of ${c.comments} comments, ${c.failures} failures`)];
});

const valeSignal = make('slop', 'slop.vale', 'Vale findings (ai-tells)', '', 'max', 'vale --output=JSON over the tracked Markdown');
const vale = () => probe([valeSignal], async () => {
  const files = tracked('*.md', ':!src/Bootstrap.Analyzers/AnalyzerReleases.*.md');
  if (!existsSync(join(ROOT, '.vale'))) {
    const sync = await exec('vale', ['sync']);
    if (sync.missing) return [valeSignal.skipped('no vale CLI: run mise install')];
  }
  const r = await exec('vale', ['--output=JSON', ...files]);
  if (r.missing) return [valeSignal.skipped('no vale CLI: run mise install')];
  return [valeSignal.measured(parse.valeAlerts(r.stdout), `${files.length} files`)];
});

const aislopSignal = make('slop', 'slop.aislop', 'aislop findings', '', 'max', `npx ${AISLOP} scan --json (.aislop/config.yml)`);
const aislop = () => probe([aislopSignal], async () => {
  const r = await exec('npx', ['--yes', AISLOP, 'scan', '.', '--json'], { env: { ...process.env, DO_NOT_TRACK: '1', AISLOP_NO_TELEMETRY: '1' } });
  if (r.missing) return [aislopSignal.skipped('no npx on the PATH')];
  return [aislopSignal.measured(parse.aislopIssues(r.stdout))];
});

const slopwatchSignal = make('slop', 'slop.slopwatch', 'slopwatch findings', '', 'max', 'dotnet tool run slopwatch -- analyze -o json');
const slopwatch = () => probe([slopwatchSignal], async () => {
  const r = await exec('dotnet', ['tool', 'run', 'slopwatch', '--', 'analyze', '-o', 'json']);
  if (r.missing) return [slopwatchSignal.skipped('no dotnet on the PATH')];
  return [slopwatchSignal.measured(parse.slopwatchIssues(r.stdout))];
});

function tests() {
  const count = make('tests', 'tests.count', 'Tests', '', 'min', 'test files tracked by git, read by scripts/change/inventory.mjs');
  const skipped = make('tests', 'tests.skipped', 'Lines that skip a test', '', 'max', 'the skip patterns of scripts/change/inventory.mjs');
  const by = { csharp: 0, typescript: 0, gherkin: 0 };
  let skips = 0;
  for (const file of tracked().filter((f) => isTest(f) && !f.includes('/fixtures/'))) {
    const source = readFileSync(join(ROOT, file), 'utf8');
    const found = testsIn(file, source);
    if (found) by[file.endsWith('.cs') ? 'csharp' : file.endsWith('.feature') ? 'gherkin' : 'typescript'] += found.length;
    skips += parse.skippedLines(file, source);
  }
  return [count.measured(by.csharp + by.typescript + by.gherkin, `${by.csharp} .NET, ${by.typescript} web and e2e, ${by.gherkin} Gherkin scenarios`), skipped.measured(skips)];
}

const OFFLINE = /ENOTFOUND|EAI_AGAIN|ECONNREFUSED|ETIMEDOUT|Unable to load the service index|No such host|network/i;
const npmSignal = make('dependencies', 'deps.npm-outdated', 'npm packages with a newer release', '', 'max', 'pnpm outdated -r --format json');
const npmOutdated = () => probe([npmSignal], async () => {
  const r = await exec('pnpm', ['outdated', '-r', '--format', 'json']);
  if (OFFLINE.test(r.stderr)) return [npmSignal.skipped(`no network: ${firstLine(r.stderr)}`)];
  const names = parse.pnpmOutdated(r.stdout);
  return [npmSignal.measured(names.length, names.slice(0, 8).join(', '))];
});
const nugetSignal = make('dependencies', 'deps.nuget-outdated', 'NuGet packages with a newer release', '', 'max', 'dotnet list package --outdated --format json');
const nugetOutdated = () => probe([nugetSignal], async () => {
  const r = await exec('dotnet', ['list', 'Bootstrap.slnx', 'package', '--outdated', '--format', 'json']);
  if (r.missing) return [nugetSignal.skipped('no dotnet on the PATH')];
  if (OFFLINE.test(r.stdout + r.stderr)) return [nugetSignal.skipped('no network to reach the NuGet feed')];
  const ids = parse.nugetOutdated(r.stdout);
  return [nugetSignal.measured(ids.length, ids.slice(0, 8).join(', '))];
});

function ciSteps(opts) {
  const file = join(opts.artifacts, '.verify/timings.jsonl');
  if (!existsSync(file)) return [make('ci', 'ci.step.*', 'Duration per pipeline step', 's', 'max', '.verify/timings.jsonl').skipped('no .verify/timings.jsonl: the pipeline has not written one')];
  return Object.values(parse.timings(readFileSync(file, 'utf8'))).sort((a, b) => b.ms - a.ms)
    .map((t) => make('ci', `ci.step.${t.id}`, `Step ${t.id}`, 's', 'max', '.verify/timings.jsonl').measured(parse.round(t.ms / 1000, 1), t.result ?? ''));
}

function repoSlug() {
  if (process.env.GITHUB_REPOSITORY) return process.env.GITHUB_REPOSITORY;
  const url = gitOut('remote', 'get-url', 'origin')?.trim() ?? '';
  return /github\.com[:/]([^/]+\/[^/]+?)(\.git)?$/.exec(url)?.[1] ?? null;
}

let runsOnce = null;
const ciRuns = () => {
  runsOnce ??= fetchRuns();
  return runsOnce;
};

async function fetchRuns() {
  const slug = repoSlug();
  if (!slug) return { runs: null, why: 'origin is not a GitHub repository' };
  const r = await exec('gh', ['api', '-X', 'GET', `repos/${slug}/actions/workflows/ci.yml/runs`, '-f', 'branch=main', '-f', 'event=push', '-f', 'per_page=100']);
  if (r.missing) return { runs: null, why: 'no gh CLI on the PATH' };
  if (/HTTP 404/.test(r.stderr + r.stdout)) return { runs: null, why: `no ci.yml workflow on GitHub for ${slug} yet, or no access to it (404)` };
  if (r.status !== 0) return { runs: null, why: `gh api: ${firstLine(r.stderr || r.stdout)}` };
  return { runs: JSON.parse(r.stdout).workflow_runs ?? [], why: '' };
}

function workflowDuration({ runs, why }) {
  const s = make('ci', 'ci.workflow-duration', 'CI workflow on main (median of the last 20 green runs)', 'min', 'max', 'GitHub Actions runs of ci.yml');
  if (!runs) return s.skipped(why);
  const green = runs.filter((r) => r.conclusion === 'success').slice(0, 20)
    .map((r) => (Date.parse(r.updated_at) - Date.parse(r.run_started_at ?? r.created_at)) / 60_000);
  return green.length ? s.measured(parse.round(parse.median(green), 1), `${green.length} runs`) : s.skipped('no green run of ci.yml on main yet');
}

async function jobsOf(slug, runId) {
  const r = await exec('gh', ['api', '-X', 'GET', `repos/${slug}/actions/runs/${runId}/jobs`, '-f', 'per_page=100']);
  return r.status === 0 ? JSON.parse(r.stdout).jobs ?? [] : null;
}

async function commitStageSignal() {
  const slug = repoSlug();
  if (process.env.GITHUB_RUN_ID && slug) return commitStage(await jobsOf(slug, process.env.GITHUB_RUN_ID), `in this run (${process.env.GITHUB_RUN_ID})`);
  const { runs } = await ciRuns();
  if (!runs || !slug) return commitStage(null, 'in the last runs on main');
  for (const run of runs.slice(0, 5)) {
    const jobs = await jobsOf(slug, run.id);
    if (jobs?.some((j) => j.name === 'commit stage' && j.conclusion === 'success')) return commitStage(jobs, `in run ${run.id}, the last on main with one`);
  }
  return commitStage([], 'in the last 5 runs on main');
}

function activeBranches(ref) {
  const refs = (gitOut('for-each-ref', '--format=%(refname:short)', 'refs/remotes/origin') ?? '').split('\n').map((l) => l.trim())
    .filter((name) => name && !['origin', 'origin/HEAD', 'origin/main'].includes(name));
  return refs.map((name) => {
    const dates = (gitOut('log', '--format=%aI', name, '--not', ref) ?? '').split('\n').filter(Boolean);
    return dates.length ? { name: name.slice('origin/'.length), firstAuthored: Math.min(...dates.map((d) => Date.parse(d))) } : null;
  }).filter(Boolean);
}

async function pipeline() {
  const ref = mainRef();
  const { runs } = await ciRuns();
  return [await commitStageSignal(), ...flakiness(runs), ...branches(readHistory(ROOT, ref), activeBranches(ref))];
}

const mainRef = () => process.env.HEALTH_MAIN_REF
  ?? ['origin/main', 'main'].find((ref) => gitOut('rev-parse', '--verify', '-q', ref) !== null) ?? 'HEAD';

async function delivery() {
  const github = await ciRuns();
  const ref = mainRef();
  const signals = dora(readHistory(ROOT, ref), github.runs).map((s) => ({
    ...s, detail: `${s.detail}; ${ref}${github.runs ? '' : `; GitHub Actions not used: ${github.why}`}`,
  }));
  return [...signals, workflowDuration(github)];
}

function aiAssisted() {
  const ref = mainRef();
  const log = gitOut('log', '--no-merges', '--format=%cI%x1f%B%x1e', ref);
  if (log === null) throw new Error(`git log ${ref} failed`);
  const commits = log.split('\x1e').map((r) => r.replace(/^\n/, '')).filter(Boolean)
    .map((r) => r.split('\x1f')).map(([date, message]) => ({ date: Date.parse(date), message }));
  return aiSignals(aiShare(commits), `Co-Authored-By trailers of the commits on ${ref}, merges left out (scripts/health/ai.mjs)`);
}

const steps = () => JSON.parse(spawnSync('node', ['scripts/verify.mjs', '--list'], { cwd: ROOT, encoding: 'utf8' }).stdout);

const opts = options(process.argv.slice(2));
let baseline = JSON.parse(readFileSync(join(ROOT, BASELINE), 'utf8'));
const versions = committedVersions(ROOT, BASELINE).map(({ where, text }) => ({ where, committed: JSON.parse(text) }));
const [first = { where: 'HEAD', committed: null }, ...others] = versions;
const safe = (fn) => async () => {
  try {
    return await fn();
  } catch (error) {
    return [make('code', `error.${fn.name}`, fn.name, '', 'max', '').skipped(firstLine(String(error.message)))];
  }
};
const groups = await Promise.all([
  () => coverage(opts, baseline), () => mutation(opts), () => complexity(opts), duplication, comments, expiring,
  vale, aislop, slopwatch, tests, npmOutdated, nugetOutdated, () => ciSteps(opts), delivery, pipeline, aiAssisted,
].map((fn) => safe(fn)()));
const signals = groups.flat().map((s) => (['dora', 'ai'].includes(s.group) ? { ...s, direction: null } : s));

if (opts.raise) {
  baseline = raise(baseline, signals);
  writeFileSync(join(ROOT, BASELINE), `${JSON.stringify(baseline, null, 2)}\n`);
}
const evaluation = evaluate(signals, baseline, first.committed, first.where);
const held = modes({ steps: steps(), signals: evaluation.results, expected: baseline.expectedModes, committed: first.committed?.expectedModes, where: first.where });
evaluation.failures.push(...held.problems);
for (const { where, committed } of others) {
  evaluation.failures.push(...loosened(baseline, committed, where).map((p) => `baseline loosened: ${p}`));
  evaluation.failures.push(...modes({ steps: steps(), signals: evaluation.results, expected: baseline.expectedModes, committed: committed.expectedModes, where }).problems
    .filter((p) => p.includes(where)));
}
const modeOf = new Map(held.practices.map((p) => [p.key, p]));
const report = {
  measured: new Date().toISOString(),
  commit: gitOut('rev-parse', 'HEAD')?.trim() ?? 'unknown',
  failures: evaluation.failures,
  modes: { counts: held.counts, gaps: held.gaps },
  steps: held.practices.filter((p) => p.kind === 'step').map(({ id, name, mode, expected, why, gap }) => ({ id, name, mode, expected, why, gap })),
  signals: evaluation.results.map((s) => {
    const { mode, expected, why, gap } = modeOf.get(s.id);
    return { ...s, mode, expectedMode: expected, expectedWhy: why, modeGap: gap };
  }),
};
mkdirSync(opts.out, { recursive: true });
writeFileSync(join(opts.out, 'health.json'), `${JSON.stringify(report, null, 2)}\n`);
writeFileSync(join(opts.out, 'index.html'), renderBoard(report));

const width = Math.max(...report.signals.map((s) => s.id.length));
for (const s of report.signals) {
  const floor = s.floor ? `${Object.keys(s.floor)[0]} ${Object.values(s.floor)[0]}` : '';
  console.log(`${s.status.toUpperCase().padEnd(6)} ${s.id.padEnd(width)} ${String(s.value ?? '-').padStart(8)} ${floor.padEnd(12)} ${s.skip ?? s.detail}`);
}
for (const gap of report.modes.gaps) console.log(`MODE   ${gap.key} is ${gap.mode}, expected ${gap.expected}: ${gap.why}`);
for (const failure of report.failures) console.error(`FAIL ${failure}`);
console.log(`board: ${join(opts.out, 'index.html')}`);
const code = exitCode(evaluation);
if (code === 3) console.log('SKIP a signal with a floor could not be measured; its reason is in the list above');
process.exit(code);
