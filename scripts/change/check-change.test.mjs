import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { cpSync, existsSync, mkdtempSync, readdirSync, readFileSync, renameSync, rmSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { runChecks, seamLine } from './checks.mjs';
import { csharpTests, gherkinTests, isTest, SKIP_PATTERNS, typescriptTests } from './inventory.mjs';

const FIXTURES = join(import.meta.dirname, 'fixtures');
const CLI = join(import.meta.dirname, '..', 'check-change.mjs');
const git = (cwd, ...args) => {
  const r = spawnSync('git', ['-c', 'user.name=fixture', '-c', 'user.email=fixture@example.invalid', '-c', 'commit.gpgsign=false', ...args], { cwd, encoding: 'utf8' });
  assert.equal(r.status, 0, r.stderr);
};

function placeTree(from, repo) {
  for (const entry of readdirSync(repo)) if (entry !== '.git') rmSync(join(repo, entry), { recursive: true });
  cpSync(from, repo, { recursive: true });
  for (const file of readdirSync(repo, { recursive: true }))
    if (file.endsWith('.fixture')) renameSync(join(repo, file), join(repo, file.slice(0, -'.fixture'.length)));
}

function fixtureRepo(name) {
  const repo = mkdtempSync(join(tmpdir(), `check-change-${name}-`));
  git(repo, 'init', '-q', '-b', 'main');
  for (const side of ['base', 'head']) {
    placeTree(join(FIXTURES, name, side), repo);
    git(repo, 'add', '-A');
    git(repo, 'commit', '-q', '-m', side);
    if (side === 'base') git(repo, 'tag', 'base');
  }
  return repo;
}

for (const name of readdirSync(FIXTURES)) {
  test(`fixture ${name}`, () => {
    const repo = fixtureRepo(name);
    const seamFile = join(FIXTURES, name, 'seam.txt');
    const seamText = existsSync(seamFile) ? readFileSync(seamFile, 'utf8') : null;
    const { results } = runChecks({ cwd: repo, base: 'base', seamText });
    const answered = Object.fromEntries(Object.entries(results).map(([id, r]) => [id, { status: r.status, findings: r.findings }]));
    assert.deepEqual(answered, JSON.parse(readFileSync(join(FIXTURES, name, 'expected.json'), 'utf8')));
    rmSync(repo, { recursive: true });
  });
}

test('the command exits 1 on a finding and 0 when clear', () => {
  const lost = fixtureRepo('xunit-test-lost');
  const clean = fixtureRepo('clean-addition');
  const exit = (cwd, ...args) => spawnSync(process.execPath, [CLI, ...args], { cwd, encoding: 'utf8' }).status;
  assert.equal(exit(lost, '--base', 'base', '--only', 'tests-lost-or-skipped'), 1);
  assert.equal(exit(clean, '--base', 'base', '--seam', join(FIXTURES, 'clean-addition', 'seam.txt')), 0);
  assert.equal(exit(clean, '--base', 'no-such-ref'), 2);
  rmSync(lost, { recursive: true });
  rmSync(clean, { recursive: true });
});

test('a test file is told by its name', () => {
  for (const path of ['tests/A/FooTests.cs', 'src/a.test.ts', 'src/b.spec.tsx', 'apps/web/e2e/todos.spec.ts', 'src/__tests__/x.ts', 'tests/Specs/Features/Lists.feature'])
    assert.ok(isTest(path), path);
  for (const path of ['src/Contest.cs', 'src/test-data.json', 'src/latest.ts']) assert.ok(!isTest(path), path);
});

test('xunit tests are named by the type whose braces enclose them', () => {
  const source = [
    'public class Outer',
    '{',
    '    private sealed record Detail(int Id);',
    '    [Fact] public void First() { }',
    '    public class Inner',
    '    {',
    '        [Theory]',
    '        [InlineData("x")]',
    '        public async Task Second(string value) { }',
    '    }',
    '    // [Fact] public void Commented() { }',
    '}',
  ].join('\n');
  assert.deepEqual(csharpTests(source), ['Outer.First', 'Inner.Second']);
});

test('vitest and playwright tests carry their describe titles', () => {
  const source = `
test.describe('lists', () => {
  test('creates one', async () => {});
  describe("nested", () => { it(\`counts {braces}\`, () => {}); });
});
test('stands alone', async () => { await test.step('a step', async () => {}); });`;
  assert.deepEqual(typescriptTests(source), ['lists > creates one', 'lists > nested > counts {braces}', 'stands alone']);
});

test('a Gherkin scenario is a test, and an outline is one test per Examples row', () => {
  const source = `
Feature: Lists
  Background:
    Given a list

  Scenario: Adding an item
    When I add the item "Pack"
    Then the mails are:
      | subject |
      | Pack    |

  Scenario Outline: A title of <length> characters
    When I add a title of <length> characters
    Examples:
      | length | outcome  |
      | 0      | refused  |
      | 1      | accepted |

  Rule: Full lists
    Example: The 201st item
      Then it is refused`;
  assert.deepEqual(gherkinTests(source), [
    'Lists > Adding an item',
    'Lists > A title of <length> characters > 0, refused',
    'Lists > A title of <length> characters > 1, accepted',
    'Lists > The 201st item',
  ]);
});

test('an @ignore tag skips a Gherkin scenario', () => {
  const skips = (line) => SKIP_PATTERNS.gherkin.some((p) => p.test(line));
  assert.ok(skips('  @ignore'));
  assert.ok(skips('  @slow @ignore'));
  assert.ok(!skips('  @ignored-by-nobody-else'));
  assert.ok(!skips('    Then nothing is @ignore'));
});

test('a seam line is a path, a folder or a glob', () => {
  assert.ok(seamLine('src/')('src/a/b.ts'));
  assert.ok(seamLine('src/cart.ts')('src/cart.ts'));
  assert.ok(seamLine('src/*.ts')('src/cart.ts'));
  assert.ok(!seamLine('src/*.ts')('src/deep/cart.ts'));
  assert.ok(seamLine('src/**/*.ts')('src/deep/er/cart.ts'));
  assert.ok(seamLine('src/**/*.ts')('src/cart.ts'));
  assert.ok(!seamLine('src/cart.ts')('src/cart.tsx'));
  assert.ok(seamLine('tests/*/Todo?Tests.cs')('tests/Unit/TodoXTests.cs'));
  assert.ok(!seamLine('src/a.ts')('lib/src/a.ts'));
});
