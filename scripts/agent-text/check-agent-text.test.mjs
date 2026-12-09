import assert from 'node:assert/strict';
import { test } from 'node:test';
import { budgetProblems, citedPaths, looserBudgets, matchesPath, textProblems } from '../check-agent-text.mjs';

const tracked = ['AGENTS.md', 'scripts/verify.mjs', 'src/Modules/Todos/Bootstrap.Modules.Todos/Domain/Item.cs', 'docs/decisions/2026-12-05-a.md'];
const input = (text) => ({ file: 'AGENTS.md', text, tracked, steps: new Set(['api-build']), rules: new Set(['CQS008']) });

test('a cited path that a tracked file matches passes, with a placeholder, a glob, a folder or a line', () => {
  const text = 'See `scripts/verify.mjs`, `src/Modules/<Name>/`, `docs/decisions/*.md`, `src/Modules/Todos/` and `scripts/verify.mjs:12`.';
  assert.deepEqual(textProblems(input(text)), []);
});

test('a cited path that nothing matches fails, once', () => {
  assert.deepEqual(textProblems(input('`src/Modules/Tasks/Domain/` and again `src/Modules/Tasks/Domain/`')), ['AGENTS.md: `src/Modules/Tasks/Domain/` matches no tracked file']);
});

test('a route, a command, an untracked output and a word are not paths', () => {
  const roots = new Set(['src', 'docs', 'scripts']);
  assert.deepEqual(citedPaths('`/api/lists`, `node scripts/x.mjs`, `.loop/7/plan.md`, `docs/health/index.html`, `src`, `todos.item.reopen`', roots), []);
});

test('a step is checked in code only, and a pipeline or a placeholder passes', () => {
  assert.deepEqual(textProblems(input('the way aspire do runs it: `aspire do ci`, `aspire do api-build`, `--step <step>`')), []);
  assert.deepEqual(textProblems(input('`node scripts/verify.mjs --step test-unt`')), ['AGENTS.md: the step test-unt is not in node scripts/verify.mjs --list']);
  assert.match(textProblems(input('```bash\naspire do everything\n```'))[0], /the step everything/);
});

test('a rule id the analyzers do not declare fails', () => {
  assert.deepEqual(textProblems(input('CQS008 holds, CQS099 does not')), ['AGENTS.md: the rule CQS099 is not in src/Bootstrap.Analyzers/Rules.cs']);
});

test('a budget counts the bytes of every file its glob matches', () => {
  const sizes = { 'AGENTS.md': 900, '.agents/skills/a/SKILL.md': 600, '.agents/skills/b/SKILL.md': 500 };
  assert.deepEqual(budgetProblems({ 'AGENTS.md': 1000, '.agents/**/*.md': 1200 }, sizes), []);
  assert.match(budgetProblems({ '.agents/**/*.md': 1000 }, sizes)[0], /holds 1100 bytes, over its budget of 1000/);
});

test('a budget only shrinks', () => {
  assert.deepEqual(looserBudgets({ 'AGENTS.md': 900 }, { 'AGENTS.md': 1000 }), []);
  assert.deepEqual(looserBudgets({ 'AGENTS.md': 900 }, undefined), []);
  assert.match(looserBudgets({ 'AGENTS.md': 1100 }, { 'AGENTS.md': 1000 })[0], /was 1000 bytes in HEAD and is 1100/);
  assert.match(looserBudgets({}, { 'AGENTS.md': 1000 })[0], /is gone/);
});

test('a link is followed from its file, to a file or a folder, and a dead one fails', () => {
  const at = (file, text) => textProblems({ ...input(text), file });
  assert.deepEqual(at('docs/decisions/2026-12-05-a.md', '[the check](../../scripts/verify.mjs#L3), [Todos](../../src/Modules/Todos/) and [a site](https://example.test/x.md)'), []);
  assert.deepEqual(at('AGENTS.md', '[The skill](.agents/skills/add-a-slice/SKILL.md) adds one.'), ['AGENTS.md: the link to .agents/skills/add-a-slice/SKILL.md leads to no tracked file']);
});

test('a cited path and a budget glob match without building a regular expression', () => {
  assert.ok(matchesPath('src/Modules/<Name>/GLOSSARY.md', 'src/Modules/Todos/GLOSSARY.md'));
  assert.ok(matchesPath('docs/decisions/', 'docs/decisions/a.md'));
  assert.ok(!matchesPath('docs/gone/', 'docs/decisions/a.md'));
  assert.ok(matchesPath('.agents/**/*.md', '.agents/skills/x/SKILL.md', { whole: true }));
  assert.ok(!matchesPath('.agents/**/*.md', '.agents/schemas/done.v1.json', { whole: true }));
  assert.ok(matchesPath('AGENTS.md', 'AGENTS.md', { whole: true }));
  assert.ok(!matchesPath('AGENTS.md', 'AGENTS.md.txt', { whole: true }));
  assert.ok(!matchesPath('a(b+)+c', 'a(b+)+cX', { whole: true }));
});
