import assert from 'node:assert/strict';
import { readFileSync } from 'node:fs';
import { test } from 'node:test';
import { editRuleMatches, findings, IRREVERSIBLE, STOP_HOOK } from './check-agent-settings.mjs';

const settings = (deny, command = `node "\${CLAUDE_PROJECT_DIR}/${STOP_HOOK}"`) => ({
  permissions: { deny: [...deny, ...IRREVERSIBLE] },
  hooks: { Stop: [{ hooks: [{ type: 'command', command }] }] },
});
const isProtected = (path) => path.startsWith('.github/') || path === 'quality.config.json';
const tracked = ['.github/workflows/ci.yml', '.github/pull_request_template.md', 'quality.config.json', 'src/a.cs'];

test('an Edit rule reads like a gitignore pattern anchored at the root', () => {
  assert.ok(editRuleMatches('Edit(/.github/**)', '.github/workflows/ci.yml'));
  assert.ok(editRuleMatches('Edit(/scripts/loop)', 'scripts/loop/publish.mjs'));
  assert.ok(editRuleMatches('Edit(/scripts/*.mjs)', 'scripts/verify.mjs'));
  assert.ok(!editRuleMatches('Edit(/scripts/*.mjs)', 'scripts/loop/publish.mjs'));
  assert.ok(!editRuleMatches('Edit(/quality.config.json)', 'apps/quality.config.json'));
  assert.ok(!editRuleMatches('Edit(/mise.toml)', 'mise.tomlx'));
  assert.ok(editRuleMatches('Edit(/scripts/check-*.mjs)', 'scripts/check-agent-settings.mjs'));
  assert.ok(!editRuleMatches('Edit(/scripts/check-*.mjs)', 'scripts/checkx.mjs'));
  assert.ok(editRuleMatches('Edit(/**/GLOSSARY.md)', 'src/Modules/Todos/GLOSSARY.md'));
  assert.ok(!editRuleMatches('Bash(git clean *)', 'git'));
});

test('settings that deny every protected file, every irreversible command and run the hook are clear', () => {
  assert.deepEqual(findings(settings(['Edit(/.github/**)', 'Edit(/quality.config.json)']), tracked, isProtected), []);
});

test('a protected file without its Edit deny rule is a finding', () => {
  assert.match(findings(settings(['Edit(/.github/**)']), tracked, isProtected).join('\n'), /quality\.config\.json judges a change/);
});

test('an Edit deny rule over a file nobody protects, or over nothing, is a finding', () => {
  const found = findings(settings(['Edit(/.github/**)', 'Edit(/quality.config.json)', 'Edit(/src/**)', 'Edit(/gone/**)']), tracked, isProtected).join('\n');
  assert.match(found, /Edit\(\/src\/\*\*\) covers src\/a\.cs, which PROTECTED/);
  assert.match(found, /Edit\(\/gone\/\*\*\) covers no tracked file/);
});

test('an Edit rule not anchored at the root is a finding', () => {
  assert.match(findings(settings(['Edit(/.github/**)', 'Edit(/quality.config.json)', 'Edit(src/**)']), tracked, isProtected).join('\n'), /starts with \//);
});

test('a missing irreversible command or a Stop hook that does not run the checks is a finding', () => {
  const s = settings(['Edit(/.github/**)', 'Edit(/quality.config.json)'], 'echo done');
  s.permissions.deny = s.permissions.deny.filter((rule) => rule !== 'Bash(gh pr merge *)');
  const found = findings(s, tracked, isProtected).join('\n');
  assert.match(found, /Bash\(gh pr merge \*\) is missing/);
  assert.match(found, /hooks\.Stop has no command/);
});

test('the settings of this repository use the same irreversible commands as the check', () => {
  const own = JSON.parse(readFileSync(new URL('../.claude/settings.json', import.meta.url), 'utf8'));
  const bash = own.permissions.deny.filter((rule) => rule.startsWith('Bash('));
  assert.deepEqual([...bash].sort(), [...IRREVERSIBLE].sort());
});
