import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { ALWAYS, MAX_BLOCKS, main, stepsFor } from './stop.mjs';

const HOOK = fileURLToPath(new URL('./stop.mjs', import.meta.url));

function repo() {
  const root = mkdtempSync(join(tmpdir(), 'stop-hook-'));
  const git = (...args) => spawnSync('git', ['-c', 'user.name=t', '-c', 'user.email=t@example.invalid', '-c', 'commit.gpgsign=false', ...args], { cwd: root });
  git('init', '-q');
  writeFileSync(join(root, '.gitignore'), '.verify/\n');
  mkdirSync(join(root, 'scripts'));
  writeFileSync(join(root, 'scripts/verify.mjs'), [
    "const id = process.argv[3];",
    "if ((process.env.FAIL_STEP ?? '') === id) { console.log(`checking ${id}`); console.error(`${id}: two findings`); process.exit(1); }",
    "console.log(`PASS ${id}`);",
  ].join('\n'));
  git('add', '.');
  git('commit', '-q', '-m', 'base');
  return root;
}
const hook = (root, env = {}, input = { session_id: 's1' }) =>
  spawnSync(process.execPath, [HOOK], { input: JSON.stringify(input), encoding: 'utf8', env: { ...process.env, CLAUDE_PROJECT_DIR: root, ...env } });

test('the steps follow the changed paths, the always-on ones first', () => {
  assert.deepEqual(stepsFor([]), []);
  assert.deepEqual(stepsFor(['README.md']), ALWAYS);
  assert.deepEqual(stepsFor(['apps/web/src/a.tsx']), [...ALWAYS, 'web-lint', 'web-typecheck', 'web-test']);
  assert.deepEqual(stepsFor(['src/Modules/Todos/A.cs', 'docs/practices/x.md']), [...ALWAYS, 'decisions', 'practices', 'api-build', 'test-unit-small']);
});

test('with nothing changed the hook runs no step and lets the agent stop', () => {
  const root = repo();
  const r = hook(root, { FAIL_STEP: 'agent-text' });
  assert.equal(r.status, 0, r.stderr);
  rmSync(root, { recursive: true });
});

test('a failing step blocks the stop with exit 2 and says which step and why on stderr', () => {
  const root = repo();
  writeFileSync(join(root, 'README.md'), 'changed\n');
  const r = hook(root, { FAIL_STEP: 'agent-settings' });
  assert.equal(r.status, 2);
  assert.match(r.stderr, /The step agent-settings fails/);
  assert.match(r.stderr, /agent-settings: two findings/);
  assert.match(r.stderr, /node scripts\/verify\.mjs --step agent-settings/);
  assert.equal(hook(root).status, 0, 'green once the step passes');
  rmSync(root, { recursive: true });
});

test(`after ${MAX_BLOCKS} blocks in a row the agent stops and a person is told`, () => {
  const root = repo();
  writeFileSync(join(root, 'README.md'), 'changed\n');
  for (let i = 1; i <= MAX_BLOCKS; i += 1) assert.equal(hook(root, { FAIL_STEP: 'change-checks' }).status, 2, `block ${i}`);
  const last = hook(root, { FAIL_STEP: 'change-checks' });
  assert.equal(last.status, 0);
  assert.match(JSON.parse(last.stdout).systemMessage, /change-checks still fails after 3 tries/);
  assert.equal(hook(root, { FAIL_STEP: 'change-checks' }).status, 2, 'the count starts again');
  assert.equal(hook(root, { FAIL_STEP: 'change-checks' }, { session_id: 'other' }).status, 2, 'another session counts on its own');
  rmSync(root, { recursive: true });
});

test('the hook stops at the first failing step and runs no step after it', () => {
  const root = repo();
  writeFileSync(join(root, 'a.cs'), 'class A {}\n');
  const ran = [];
  const result = main({ root, input: {}, runStep: (_, id) => { ran.push(id); return { ok: id !== 'agent-settings', output: 'no' }; } });
  assert.equal(result.code, 2);
  assert.deepEqual(ran, ['agent-text', 'agent-settings']);
  rmSync(root, { recursive: true });
});
