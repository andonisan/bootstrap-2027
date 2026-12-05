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
