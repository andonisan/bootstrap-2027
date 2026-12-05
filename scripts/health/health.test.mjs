import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { renderBoard } from './board.mjs';
import { dora, fixedByGit, readHistory, redStretches } from './dora.mjs';
import * as parse from './parsers.mjs';
import { evaluate, exitCode, loosened, raise, reportOnly } from './ratchet.mjs';

const fixture = (name) => readFileSync(join(import.meta.dirname, 'fixtures', name), 'utf8');

test('cobertura: line coverage per package and in total, in percent', () => {
  assert.deepEqual(parse.coberturaPackages(fixture('cobertura.xml')), { 'Bootstrap.Modules.Todos': 99.58, 'Bootstrap.BuildingBlocks': 98 });
  assert.equal(parse.coberturaTotal(fixture('cobertura.xml')), 90);
  assert.throws(() => parse.coberturaTotal('<nothing/>'), /line-rate/);
});

test('mutation score counts killed and timed-out over every valid mutant', () => {
  const r = parse.mutationScore(fixture('mutation-report.json'));
  assert.deepEqual(r, { score: 66.67, detected: 4, undetected: 2, survived: 1, noCoverage: 1 });
  assert.throws(() => parse.mutationScore({ files: {} }), /no valid mutants/);
});

test('complexity offenders are the methods over the gate, with the worst listed', () => {
  const r = parse.complexityOffenders(fixture('cobertura.xml'));
  assert.equal(r.offenders, 1);
  assert.equal(r.methods, 2);
  assert.match(r.worst[0], /^TodoEndpoints\.Tangled CC 16 CRAP 272$/);
});

test('jscpd, vale, aislop and slopwatch reports', () => {
  assert.deepEqual(parse.duplication(fixture('jscpd-report.json')), { percentage: 1.08, clones: 2, lines: 2782 });
  assert.equal(parse.valeAlerts(fixture('vale.json')), 3);
  assert.equal(parse.aislopIssues(fixture('aislop.json')), 2, 'a skipped engine does not count');
  assert.equal(parse.slopwatchIssues(fixture('slopwatch.json')), 1);
  assert.throws(() => parse.slopwatchIssues('{}'), /totalIssues/);
});

test('outdated packages are counted once each', () => {
  assert.deepEqual(parse.nugetOutdated(fixture('nuget-outdated.json')), ['Microsoft.Data.SqlClient', 'Polly.Core']);
  assert.throws(() => parse.nugetOutdated('{"problems":[{"text":"Unable to load the service index"}]}'), /service index/);
  assert.deepEqual(parse.pnpmOutdated(fixture('pnpm-outdated.json')), ['jscpd', 'vite']);
  assert.deepEqual(parse.pnpmOutdated(''), []);
});

test('timings keep the last run of each step', () => {
  const t = parse.timings(fixture('timings.jsonl'));
  assert.deepEqual(Object.keys(t), ['api-build', 'web-test']);
  assert.equal(t['api-build'].ms, 45210);
});

test('skips, comments and the comment budget line', () => {
  assert.equal(parse.skippedLines('a.test.ts', fixture('skip-sample.ts.txt')), 1);
  assert.equal(parse.skippedLines('FooTests.cs', fixture('SkipSample.cs.txt')), 1);
  assert.equal(parse.skippedLines('notes.txt', fixture('skip-sample.ts.txt')), 0);
  assert.deepEqual(parse.commentLines('// a\nconst b = 1;\n\n/* c */\n'), { comments: 2, code: 1 });
  assert.deepEqual(parse.commentBudget('diff against abc: 577 code lines and 43 comment lines added; budget 59'),
    { code: 577, comments: 43, budget: 59, used: 72.88 });
  assert.throws(() => parse.commentBudget('nothing'), /budget line/);
  assert.equal(parse.median([3, 1, 2]), 2);
  assert.equal(parse.median([4, 1, 2, 3]), 2.5);
  assert.equal(parse.median([]), null);
});

const signal = (id, value, direction = 'min', extra = {}) => ({ id, group: 'code', name: id, unit: '', direction, value, ...extra });

test('ratchet: at, above and below a floor, and a ceiling', () => {
  const baseline = { floors: { a: { min: 90 }, b: { min: 90 }, c: { min: 90 }, d: { max: 0 } } };
  const { results, failures } = evaluate([signal('a', 90), signal('b', 95), signal('c', 89.99), signal('d', 1, 'max')], baseline, null);
  assert.deepEqual(results.map((r) => r.status), ['ok', 'better', 'worse', 'worse']);
  assert.deepEqual(failures, ['c: 89.99 is worse than its min 90', 'd: 1 is worse than its max 0']);
});

test('ratchet: a measured signal without a floor fails, and so does a floor nothing measures', () => {
  const { failures } = evaluate([signal('new', 1)], { floors: { gone: { min: 1 } } }, null);
  assert.equal(failures.length, 2);
  assert.match(failures[0], /new: measured 1 but has no floor/);
  assert.match(failures[1], /gone: has a floor but no signal measures it/);
});

test('ratchet: a baseline looser than HEAD fails, whether lowered, removed, flipped or made report-only', () => {
  const head = { floors: { a: { min: 90 }, b: { min: 90 }, c: { max: 0 }, d: { min: 50 } } };
  const now = { floors: { a: { min: 89 }, c: { min: 0 }, d: { min: 50 } }, reportOnly: { 'b': 'quiet' } };
  assert.deepEqual(loosened(now, head), [
    'a: min 89 is looser than 90 in HEAD',
    'b: the floor min 90 of HEAD is gone',
    'c: the floor changed from max to min',
  ]);
  const { failures } = evaluate([signal('a', 95), signal('b', 95), signal('c', 0), signal('d', 60)], now, head);
  assert.ok(failures.includes('b: report-only now, but HEAD had a floor'));
  assert.equal(loosened({ floors: { a: { min: 95 } } }, { floors: { a: { min: 90 } } }).length, 0, 'tighter is fine');
});

test('ratchet: a floor with noise passes a measurement within it, and raising keeps the noise', () => {
  const baseline = { floors: { w: { min: 69.49, noise: 2 } } };
  const { results, failures } = evaluate([signal('w', 69.07)], baseline, null);
  assert.deepEqual([results[0].status, failures], ['ok', []]);
  assert.deepEqual(evaluate([signal('w', 67)], baseline, null).failures, ['w: 67 is worse than its min 69.49 (noise 2)']);
  assert.deepEqual(raise(baseline, [signal('w', 71)]).floors.w, { min: 71, noise: 2 });
  assert.deepEqual(raise(baseline, [signal('w', 69.07)]).floors.w, { min: 69.49, noise: 2 });
  assert.deepEqual(loosened({ floors: { w: { min: 69.49, noise: 3 } } }, baseline), ['w: min 69.49 (noise 3) is looser than 69.49 (noise 2) in HEAD']);
});

test('ratchet: report-only signals and skips', () => {
  const baseline = { floors: { cov: { min: 90 } }, reportOnly: { 'dora.*': 'too little history', 'deps.npm': 'upstream' } };
  assert.equal(reportOnly('dora.lead-time', baseline.reportOnly), 'too little history');
  assert.equal(reportOnly('deps.npm', baseline.reportOnly), 'upstream');
  assert.equal(reportOnly('deps.nuget', baseline.reportOnly), null);
  const reported = evaluate([signal('dora.lead-time', 5, null), signal('deps.npm', 3, 'max', { skip: 'offline' })], baseline, null);
  assert.deepEqual(reported.results.map((r) => r.status), ['report', 'skip']);
  assert.equal(exitCode(reported), 1, 'the floor of cov is measured by nothing');
  const skipped = evaluate([signal('cov', null, 'min', { skip: 'no report' })], baseline, null);
  assert.equal(skipped.failures.length, 0);
  assert.equal(exitCode(skipped), 3);
  assert.equal(exitCode(evaluate([signal('cov', 91)], baseline, null)), 0);
});

test('raise moves floors only towards better and adds the missing ones', () => {
  const baseline = { floors: { up: { min: 90 }, down: { min: 90 }, ceiling: { max: 5 } }, reportOnly: { 'dora.*': 'later' } };
  const raised = raise(baseline, [
    signal('up', 93), signal('down', 80), signal('ceiling', 2, 'max'), signal('fresh', 7, 'max'),
    signal('dora.lead-time', 3, null), signal('skipped', null, 'min', { skip: 'no report' }),
  ]);
  assert.deepEqual(raised.floors, { ceiling: { max: 2 }, down: { min: 90 }, fresh: { max: 7 }, up: { min: 93 } });
  assert.deepEqual(raised.reportOnly, baseline.reportOnly);
});

const HOUR = 3_600_000;
const T0 = Date.parse('2026-11-02T09:00:00Z');
const change = (sha, hours, extra = {}) => ({ sha, merge: false, authored: T0 + hours * HOUR, committed: T0 + hours * HOUR, message: `change ${sha}`, members: [], ...extra });

test('dora from git alone: frequency, lead time, a reverted change and its restore time', () => {
  const changes = [
    change('aaa1111', 0, { committed: T0 + 4 * HOUR }),
    change('bbb2222', 24, { merge: true, members: [{ sha: 'ccc3333', authored: T0 + 10 * HOUR, message: 'work' }] }),
    change('ddd4444', 30, { message: 'Revert "work"\n\nThis reverts commit ccc3333.\n' }),
    change('eee5555', 48, { message: 'Arregla el outbox\n\nFixes: aaa1111\n' }),
  ];
  assert.deepEqual([...fixedByGit(changes)], [['bbb2222', T0 + 30 * HOUR], ['aaa1111', T0 + 48 * HOUR]]);
  const now = T0 + 4 * HOUR + 14 * 24 * HOUR;
  const [frequency, lead, failure, restore] = dora(changes, null, { now });
  assert.equal(frequency.value, 2, '4 changes in 2 weeks');
  assert.match(frequency.detail, /CI status unknown/);
  assert.equal(lead.value, 2, 'median of 4, 14, 0 and 0 hours');
  assert.equal(failure.value, 50);
  assert.equal(restore.value, 25, 'median of 6 and 44 hours');
});

test('dora with CI runs: only green pushes deploy, red ones fail, and restore is how long main stayed red', () => {
  const changes = [change('aaa1111', 0), change('bbb2222', 1), change('ccc3333', 2), change('ddd4444', 3)];
  const at = (h) => new Date(T0 + h * HOUR).toISOString();
  const runs = [
    { head_sha: 'aaa1111', conclusion: 'success', created_at: at(0), updated_at: at(0.5) },
    { head_sha: 'bbb2222', conclusion: 'failure', created_at: at(1), updated_at: at(1.5) },
    { head_sha: 'ccc3333', conclusion: 'failure', created_at: at(2), updated_at: at(2.5) },
    { head_sha: 'ddd4444', conclusion: 'success', created_at: at(3), updated_at: at(4.5) },
    { head_sha: 'eee5555', conclusion: 'cancelled', created_at: at(5), updated_at: at(5.1) },
  ];
  assert.deepEqual(redStretches(runs), { stretches: [3 * HOUR], redNow: false });
  const [frequency, , failure, restore] = dora(changes, runs, { now: T0 + 7 * 24 * HOUR });
  assert.equal(frequency.value, 2);
  assert.equal(failure.value, 50);
  assert.equal(restore.value, 3);
  assert.match(frequency.source, /GitHub Actions/);
  assert.equal(redStretches([{ conclusion: 'failure', created_at: at(0), updated_at: at(1) }]).redNow, true);
});

test('dora reads first-parent history, with a merged branch\'s commits as members', () => {
  const repo = mkdtempSync(join(tmpdir(), 'health-dora-'));
  const git = (date, ...args) => {
    const env = { ...process.env, GIT_AUTHOR_DATE: date, GIT_COMMITTER_DATE: date };
    const r = spawnSync('git', ['-c', 'user.name=fixture', '-c', 'user.email=fixture@example.invalid', '-c', 'commit.gpgsign=false', ...args], { cwd: repo, encoding: 'utf8', env });
    assert.equal(r.status, 0, r.stderr);
  };
  const commit = (date, name) => {
    writeFileSync(join(repo, name), name);
    git(date, 'add', name);
    git(date, 'commit', '-q', '-m', name);
  };
  git('2026-11-01T08:00:00Z', 'init', '-q', '-b', 'main');
  commit('2026-11-01T08:00:00Z', 'first');
  git('2026-11-01T09:00:00Z', 'checkout', '-q', '-b', 'feature');
  commit('2026-11-01T09:00:00Z', 'one');
  commit('2026-11-01T10:00:00Z', 'two');
  git('2026-11-01T12:00:00Z', 'checkout', '-q', 'main');
  git('2026-11-01T12:00:00Z', 'merge', '-q', '--no-ff', '-m', 'merge feature', 'feature');
  const history = readHistory(repo, 'main');
  assert.deepEqual(history.map((c) => [c.merge, c.members.length]), [[false, 0], [true, 2]]);
  const [, lead] = dora(history, null, { now: Date.parse('2026-11-02T00:00:00Z') });
  assert.equal(lead.value, 1.5, 'median of 0 h and 3 h: the merge waited 3 h for its first commit');
});

test('the board is one HTML file with the report inside, and no data can close its script', () => {
  const html = renderBoard({ measured: '2026-12-05T08:00:00.000Z', commit: 'abcdef1234567', failures: [],
    signals: [{ id: 'x', group: 'code', name: '</script><b>', unit: '%', value: 1, status: 'ok', floor: { min: 1 } }] });
  assert.match(html, /<script type="application\/json" id="health">/);
  assert.ok(!html.includes('</script><b>'));
  assert.match(html, /prefers-color-scheme: dark/);
  assert.match(html, /name="viewport"/);
  assert.doesNotMatch(html, /<progress|role="progressbar"/);
});
