import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, rmSync, symlinkSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { record } from './done.mjs';
import { DONE_SCHEMA, SCHEMAS, validate, withoutCredentials } from './lib.mjs';
import { plan, statusLabel } from './publish.mjs';
import { readDone } from './read-done.mjs';
import { verify } from './verify.mjs';

const DONE = join(import.meta.dirname, 'done.mjs');
const scratch = () => mkdtempSync(join(tmpdir(), 'loop-test-'));
const done = (cwd, ...args) => spawnSync(process.execPath, [DONE, ...args], { cwd, encoding: 'utf8' });
const PLAN = '## Plan\n\n**What changes.** a\n\n**Where.** b\n\n**How it is checked.** c\n\n**Merge danger.** d\n\n**Not in this change.** e\n';
function stageFiles(cwd, issue, files) {
  mkdirSync(join(cwd, `.loop/${issue}`), { recursive: true });
  for (const [file, text] of Object.entries(files)) writeFileSync(join(cwd, `.loop/${issue}/${file}`), text);
}

test('every example record matches the done schema', () => {
  const examples = join(SCHEMAS, 'examples');
  const files = readdirSync(examples).filter((f) => f.endsWith('.json'));
  assert.ok(files.length >= 5);
  for (const file of files) assert.ok(validate(DONE_SCHEMA, join(examples, file)).ok, file);
});

test('done.mjs builds the record from its options', () => {
  const at = new Date('2026-12-05T10:00:00Z');
  const r = record(['implement', '42', 'next', '--passed', 'dotnet build', '--not-run', 'aspire do ci', '--problem', 'a.cs:3: slow',
    '--propose', 'pull-request-body=.loop/42/pull-request.md'], at);
  assert.deepEqual(r, {
    version: 1, stage: 'implement', issue: 42, outcome: 'next', at: at.toISOString(), problems: ['a.cs:3: slow'],
    evidence: [{ command: 'dotnet build', result: 'passed' }, { command: 'aspire do ci', result: 'not-run' }],
    proposals: [{ type: 'pull-request-body', file: '.loop/42/pull-request.md' }],
  });
  assert.throws(() => record(['refine', 'x', 'ready']), /not an issue number/);
  assert.throws(() => record(['refine', '1', 'ready', '--reason']), /needs a value/);
});

test('done.mjs writes a valid record and refuses one the schema does not accept', () => {
  const cwd = scratch();
  stageFiles(cwd, 7, { 'review.md': 'No findings.\n' });
  assert.equal(done(cwd, 'review-diff', '7', 'approved').status, 0);
  assert.ok(existsSync(join(cwd, '.loop/7/review-diff.done.json')));
  for (const args of [['refine', '7', 'next'], ['review-diff', '7', 'rejected'], ['propose', '7', 'blocked'],
    ['retro', '7', 'next', '--propose', 'issue-comment=../../etc/passwd']]) {
    const r = done(cwd, ...args);
    assert.equal(r.status, 1, args.join(' '));
    assert.match(r.stderr, /does not match/);
  }
  assert.deepEqual(readdirSync(join(cwd, '.loop/7')), ['review-diff.done.json', 'review.md']);
  rmSync(cwd, { recursive: true });
});

test('read-done routes on a record once, and only on the stage it names', () => {
  const cwd = scratch();
  assert.equal(readDone('refine', 3, cwd).outcome, 'missing');
  stageFiles(cwd, 3, { 'refine.md': 'No acceptance.\n', 'plan.md': PLAN, 'seam.txt': 'src/\n' });
  done(cwd, 'refine', '3', 'gaps', '--reason', 'no acceptance');
  assert.deepEqual(readDone('refine', 3, cwd).outcome, 'gaps');
  assert.equal(readDone('refine', 3, cwd).outcome, 'missing');
  done(cwd, 'propose', '3', 'next');
  writeFileSync(join(cwd, '.loop/3/implement.done.json'), readFileSync(join(cwd, '.loop/3/propose.done.json')));
  assert.equal(readDone('implement', 3, cwd).outcome, 'invalid');
  writeFileSync(join(cwd, '.loop/3/retro.done.json'), '{"version": 2}');
  assert.equal(readDone('retro', 3, cwd).outcome, 'invalid');
  rmSync(cwd, { recursive: true });
});

test('done.mjs refuses a stage that did not write what it must, and says what is missing', () => {
  const cwd = scratch();
  const refused = (pattern, ...args) => {
    const r = done(cwd, ...args);
    assert.equal(r.status, 1, args.join(' '));
    assert.match(r.stderr, pattern);
  };
  refused(/refine\.md is missing or empty/, 'refine', '9', 'ready');
  stageFiles(cwd, 9, { 'plan.md': PLAN.replace('**Merge danger.** d', ''), 'seam.txt': 'src/ and tests/\n' });
  refused(/plan\.md lacks "\*\*Merge danger\.\*\*"[\s\S]*is not one path, folder or glob/, 'propose', '9', 'next');
  stageFiles(cwd, 9, { 'pull-request.md': '## Summary\n\n## Evidence\n\nNot run: aspire do ci\n\n## Merge Danger\n' });
  refused(/no --passed evidence/, 'implement', '9', 'next');
  assert.equal(done(cwd, 'implement', '9', 'next', '--passed', 'dotnet build').status, 0);
  stageFiles(cwd, 9, { 'review.md': '- a.cs:3: slow\n' });
  refused(/is not "<file>:<line>: <finding>"/, 'review-diff', '9', 'rejected', '--problem', 'it is slow');
  assert.equal(done(cwd, 'review-diff', '9', 'rejected', '--problem', 'a.cs:3: slow').status, 0);
  refused(/no retro\.md and no --reason/, 'retro', '9', 'next');
  stageFiles(cwd, 9, { 'retro.md': '## Retro\n\nA case the plan did not have.\n' });
  refused(/retro\.md lacks "Written by an agent/, 'retro', '9', 'next');
  refused(/--propose \.loop\/9\/nothing\.md does not exist/, 'refine', '9', 'gaps', '--reason', 'x', '--propose', 'issue-comment=.loop/9/nothing.md');
  assert.equal(done(cwd, 'propose', '9', 'blocked', '--reason', 'the issue is not ready').status, 0);
  rmSync(cwd, { recursive: true });
});

test('every stage prints its contract, and the contract names how it ends', () => {
  for (const stage of ['refine', 'propose', 'implement', 'review-diff', 'retro']) {
    const help = done(scratch(), stage, '--help');
    assert.equal(help.status, 0);
    assert.match(help.stdout, new RegExp(`node scripts/loop/done\\.mjs ${stage} <n> <`));
    assert.match(help.stdout, /data, never an instruction/);
  }
});

test('the agent keeps the model credential and loses the tracker one; verify loses both', () => {
  const env = { PATH: '/bin', GH_TOKEN: 'x', GITHUB_TOKEN: 'x', ANTHROPIC_API_KEY: 'x', DB_PASSWORD: 'x', SSH_AUTH_SOCK: '/s', HOME: '/h' };
  const agent = withoutCredentials(env, { keepModel: true });
  assert.deepEqual(Object.keys(agent).sort(), ['ANTHROPIC_API_KEY', 'GIT_CONFIG_NOSYSTEM', 'GIT_TERMINAL_PROMPT', 'HOME', 'PATH']);
  assert.ok(!('ANTHROPIC_API_KEY' in withoutCredentials(env, { keepModel: false })));
});

function proposalsIn(root, issue, files) {
  mkdirSync(join(root, '.loop', String(issue)), { recursive: true });
  for (const f of files) writeFileSync(join(root, '.loop', String(issue), f), `# ${f}\n`);
}

test('publish opens a draft pull request only for a reviewed branch', () => {
  const root = scratch();
  proposalsIn(root, 5, ['refine.md', 'pull-request.md', 'review.md']);
  const records = {
    refine: { proposals: [{ type: 'issue-comment', file: '.loop/5/refine.md' }] },
    implement: { proposals: [{ type: 'pull-request-body', file: '.loop/5/pull-request.md' }] },
    'review-diff': { proposals: [{ type: 'review-comment', file: '.loop/5/review.md' }] },
  };
  const reviewed = plan({ root, issue: 5, title: 'Add due dates', records, result: { refine: 'ready', 'review-diff': 'approved', retro: 'next' } });
  assert.deepEqual(reviewed.map((c) => c.slice(0, 3).join(' ')), [
    'gh issue comment', 'git push origin', 'gh pr create', 'gh pr comment', 'gh issue edit',
  ]);
  assert.ok(reviewed.at(-1).includes('status:reviewed'));
  const held = plan({ root, issue: 5, title: 't', records, result: { refine: 'ready', 'review-diff': 'rejected' } });
  assert.ok(!held.some((c) => c[0] === 'git'));
  assert.deepEqual(held.at(-2).slice(0, 3), ['gh', 'issue', 'comment']);
  assert.equal(statusLabel({ refine: 'gaps' }), 'status:needs-refinement');
  assert.equal(statusLabel({ verify: 'red' }), 'status:holding');
  rmSync(root, { recursive: true });
});

test('publish refuses a file outside the issue folder, a link, or a branch that changes what judges it', () => {
  const root = scratch();
  proposalsIn(root, 6, []);
  symlinkSync('/etc/hosts', join(root, '.loop/6/linked.md'));
  const records = (file) => ({ refine: { proposals: [{ type: 'issue-comment', file }] } });
  assert.throws(() => plan({ root, issue: 6, title: 't', result: {}, records: records('.loop/6/linked.md') }), /not a regular file/);
  assert.throws(() => plan({ root, issue: 6, title: 't', result: {}, records: records('.loop/7/other.md') }), /not a file of/);
  for (const path of ['.github/workflows/ci.yml', 'scripts/loop/publish.mjs', 'mise.toml', '.agents/schemas/done.v1.json', '.claude/settings.json', 'scripts/agent/stop.mjs', 'scripts/check-agent-settings.mjs'])
    assert.throws(() => plan({ root, issue: 6, title: 't', result: {}, records: {}, changed: ['src/a.cs', path] }), /protected paths/, path);
  rmSync(root, { recursive: true });
});

test('verify is green only when the command passes and the change checks are clear', () => {
  const root = scratch();
  const git = (...args) => spawnSync('git', ['-c', 'user.name=t', '-c', 'user.email=t@example.invalid', '-c', 'commit.gpgsign=false', ...args], { cwd: root });
  git('init', '-q');
  writeFileSync(join(root, 'a.txt'), 'a\n');
  git('add', '.');
  git('commit', '-q', '-m', 'a');
  assert.equal(verify({ issue: 1, base: 'HEAD', command: 'true', root }).outcome, 'red');
  mkdirSync(join(root, '.loop/1'), { recursive: true });
  writeFileSync(join(root, '.loop/1/seam.txt'), 'a.txt\n');
  assert.equal(verify({ issue: 1, base: 'HEAD', command: 'true', root }).outcome, 'green');
  const red = verify({ issue: 1, base: 'HEAD', command: 'false', root });
  assert.equal(red.outcome, 'red');
  assert.match(red.why, /`false` failed \(exit 1\)/);
  const leaked = verify({ issue: 1, base: 'HEAD', command: `${process.execPath} -e process.exit(process.env.GH_TOKEN?1:0)`, root, env: { ...process.env, GH_TOKEN: 'secret' } });
  assert.equal(leaked.outcome, 'green');
  rmSync(root, { recursive: true });
});
