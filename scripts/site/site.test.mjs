import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { join } from 'node:path';
import { test } from 'node:test';
import { catalogConfig, groupSteps, landingPage, rewriteDecisionLinks } from './landing.mjs';

const ROOT = join(import.meta.dirname, '../..');
const steps = JSON.parse(spawnSync('node', ['scripts/verify.mjs', '--list'], { cwd: ROOT, encoding: 'utf8' }).stdout);

test('every step of verify.mjs has a group on the landing page', () => {
  const groups = groupSteps(steps);
  assert.equal(groups.reduce((sum, group) => sum + group.steps.length, 0), steps.length);
});

test('a step without a group, or a group entry without a step, fails', () => {
  assert.throws(() => groupSteps([...steps, { id: 'new-step' }]), /no group for new-step/);
  assert.throws(() => groupSteps(steps.filter((step) => step.id !== 'trivy')), /no such step trivy/);
});

test('decision links point at GitHub; other links stay', () => {
  const text = '- [Mail](../../../decisions/2026-12-05-mail-through-mailpit.md) and [the event](../events/TodoItemAssigned)';
  assert.equal(rewriteDecisionLinks(text),
    '- [Mail](https://github.com/andonisan/bootstrap-2027/blob/main/docs/decisions/2026-12-05-mail-through-mailpit.md) and [the event](../events/TodoItemAssigned)');
});

test('the catalog fails its build on a broken link or anchor, without telemetry', () => {
  const config = catalogConfig('/x/catalog/');
  assert.match(config, /"onBrokenLinks": "error"/);
  assert.match(config, /"onBrokenAnchors": "error"/);
  assert.match(config, /"telemetry": false/);
  assert.match(config, /"base": "\/x\/catalog\/"/);
});

test('the landing page reads its numbers from the build and escapes them', () => {
  const html = landingPage({
    steps,
    health: { failures: [], signals: [{ floor: { min: 1 } }, {}, {}] },
    baseline: { floors: { a: {}, b: {} } },
    tokens: ':root { --background: #fff; }',
    commit: '<abcdef0123>',
  });
  assert.match(html, new RegExp(`runs ${steps.length} steps`));
  assert.match(html, /holds 2 floors/);
  assert.match(html, /nothing got worse, and 2 more signals/);
  assert.match(html, /&lt;abcdef/);
  assert.doesNotMatch(html, /<abcdef/);
  for (const href of ['health/', 'architecture/', 'catalog/']) assert.match(html, new RegExp(`href="${href}"`));
});

test('the landing page shows the mode of each step, the gaps, the AI share next to the checks and the trend of a floor', () => {
  const reporting = steps.map((step) => (step.id === 'module-coupling' ? { ...step, mode: 'report' } : step));
  const signals = [
    { id: 'tests.count', name: 'Tests', value: 300, floor: { min: 278 } },
    { id: 'ai.assisted-commits', name: 'AI', unit: '%', value: 97.5, count: 78, total: 80 },
  ];
  const health = {
    failures: [], signals,
    steps: [{ id: 'module-coupling', mode: 'report', expected: 'threshold', why: 'later', gap: true }],
    modes: { gaps: [{ key: 'step:module-coupling', mode: 'report', expected: 'threshold', why: 'later <soon>' }] },
  };
  const run = (commit, value) => ({ commit, date: '2026-12-05', values: { 'tests.count': value }, floors: { 'tests.count': 278 } });
  const html = landingPage({
    steps: reporting, health, baseline: { floors: { 'tests.count': {} } }, tokens: '', commit: 'abc',
    history: { version: 1, runs: [run('a', 280), run('b', 300)] },
  });
  assert.match(html, new RegExp(`${steps.length - 1} of them block`));
  assert.match(html, /class="mode-report" title="report, expected threshold: later"><code>module-coupling<\/code> <small>report &rarr; threshold<\/small>/);
  assert.match(html, /Not yet in their mode/);
  assert.match(html, /later &lt;soon&gt;/);
  assert.match(html, /co-wrote 97\.5% of the commits on main \(78 of 80\)/);
  assert.match(html, new RegExp(`same ${steps.length - 1} blocking steps and 1 floors`));
  assert.match(html, /<td class="trend"><svg class="spark"/);
});

test('without history, gaps or the AI share, the landing page leaves them out', () => {
  const html = landingPage({ steps, health: { failures: [], signals: [{ floor: { min: 1 } }] }, baseline: { floors: { a: {} } }, tokens: '', commit: 'abc' });
  assert.doesNotMatch(html, /<svg/);
  assert.doesNotMatch(html, /Not yet in their mode/);
  assert.doesNotMatch(html, /co-wrote/);
});

test('the landing page links the Gherkin report and the SBOM only when the build published them', () => {
  const page = (published) => landingPage({
    steps, health: { failures: [], signals: [] }, baseline: { floors: {} }, tokens: '', commit: 'abc', published,
  });
  assert.doesNotMatch(page({}), /href="specs\/"|sbom\.cdx\.json/);
  assert.match(page({ specs: true, sbom: true }), /href="specs\/"/);
  assert.match(page({ specs: true, sbom: true }), /href="sbom\/sbom\.cdx\.json"/);
});
