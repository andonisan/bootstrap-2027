import assert from 'node:assert/strict';
import { test } from 'node:test';
import { latestVerdicts, markOf, NAME, problems, render } from '../verification-report.mjs';

const HEAD = 'a'.repeat(40);
const OLD = 'b'.repeat(40);
const MERGE = 'c'.repeat(40);
const STEPS = [
  { id: 'install', name: 'pnpm install', stage: 'commit' },
  { id: 'web-test', name: 'web: tests', stage: 'commit' },
  { id: 'e2e', name: 'e2e: Playwright', stage: 'acceptance' },
];

const report = (overrides = {}) => {
  const body = render({ steps: STEPS, verdicts: new Map(), head: HEAD, tested: MERGE, sameTree: true, ...overrides });
  return { name: NAME, commit_oid: HEAD, body };
};

test('the last verdict of a step wins, as when a stage runs a step again', () => {
  const lines = [
    { id: 'web-test', result: 'FAIL', ms: 1200 },
    { id: 'install', result: 'PASS', ms: 3000 },
    { id: 'web-test', result: 'PASS', ms: 900 },
  ].map((l) => JSON.stringify(l)).join('\n');
  assert.deepEqual([...latestVerdicts(`${lines}\n\n`)], [['web-test', { result: 'PASS', ms: 900 }], ['install', { result: 'PASS', ms: 3000 }]]);
});

test('the report counts each verdict, lists the failures, and says a step that did not run', () => {
  const verdicts = new Map([['install', { result: 'PASS', ms: 3000 }], ['web-test', { result: 'FAIL', ms: 1200 }]]);
  const body = render({ steps: STEPS, verdicts, head: HEAD, tested: MERGE, sameTree: true, run: 'https://example.invalid/run' });
  assert.match(body, /\*\*1 passed, 1 failed, 0 skipped, 1 not run\*\*, of 3 steps/);
  assert.match(body, /Failed:\n\n- `web-test`: web: tests\n/);
  assert.match(body, /\| acceptance \| `e2e` \| not run \| {2}\|/);
  assert.match(body, /\| commit \| `install` \| PASS \| 3\.0s \|/);
  assert.match(body, /Head `aaaaaaa`, tested as `ccccccc`, the same tree as the head\. \[The run\]\(https:\/\/example\.invalid\/run\)\./);
  assert.deepEqual(markOf(body), { head: HEAD, tested: MERGE, sameTree: true });
});

test('the report takes only full commit ids', () => {
  assert.throws(() => render({ steps: STEPS, verdicts: new Map(), head: 'aaaaaaa', tested: MERGE, sameTree: true }), /full commit id/);
});

test('a report of the head, tested as the head\'s own tree, is the evidence the review accepts', () => {
  assert.deepEqual(problems({ head: HEAD, artifacts: [report()] }), []);
});

test('an artifact of an older commit, or of none, is refused, and so is a missing report', () => {
  const screenshots = { name: 'screenshots', commit_oid: OLD, body: '' };
  const notes = { name: 'notes', commit_oid: null, body: '' };
  assert.deepEqual(problems({ head: HEAD, artifacts: [{ ...report(), commit_oid: OLD }, screenshots, notes] }), [
    `"${NAME}" describes commit bbbbbbb, not the head aaaaaaa`,
    '"screenshots" describes commit bbbbbbb, not the head aaaaaaa',
    '"notes" describes no commit, not the head aaaaaaa',
    `no "${NAME}" of the head aaaaaaa`,
  ]);
});

test('a report tied to the head is refused when its content is of another commit, of the head merged into its base, or not this script\'s', () => {
  assert.deepEqual(problems({ head: HEAD, artifacts: [{ ...report({ head: OLD }), commit_oid: HEAD }] }), [`"${NAME}" is tied to the head aaaaaaa but reports on bbbbbbb`]);
  assert.deepEqual(problems({ head: HEAD, artifacts: [report({ sameTree: false })] }), [`"${NAME}" tested the head merged into its base, not the head: rebase the branch on its base`]);
  assert.deepEqual(problems({ head: HEAD, artifacts: [{ name: NAME, commit_oid: HEAD, body: 'all green' }] }), [`"${NAME}" has no verification-report mark: it was not written by this script`]);
});
