import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, renameSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { expandBraces, matchesGlob, parseFrontmatter } from '../check-decisions.mjs';

const FIXTURES = join(import.meta.dirname, 'fixtures');
const CLI = join(import.meta.dirname, '..', 'check-decisions.mjs');
// Every fixture repository has these files, so scopes and modules have something to match.
const COMMON = ['README.md', 'src/app/main.ts', 'src/Modules/Todos/readme.txt', 'src/Modules/Notifications/readme.txt'];
const STEPS = ['test-unit', 'decisions'];

const git = (cwd, ...args) => {
  const r = spawnSync('git', ['-c', 'user.name=fixture', '-c', 'user.email=fixture@example.invalid', '-c', 'commit.gpgsign=false', ...args], { cwd, encoding: 'utf8' });
  assert.equal(r.status, 0, r.stderr);
};

/** A git repository with the fixture's decisions (their `.fixture` suffix dropped) and the common files, all tracked. */
function fixtureRepo(name) {
  const repo = mkdtempSync(join(tmpdir(), `check-decisions-${name}-`));
  cpSync(join(FIXTURES, name, 'docs'), join(repo, 'docs'), { recursive: true });
  for (const file of readdirSync(join(repo, 'docs/decisions')))
    renameSync(join(repo, 'docs/decisions', file), join(repo, 'docs/decisions', file.replace(/\.fixture$/, '')));
  for (const file of COMMON) {
    mkdirSync(dirname(join(repo, file)), { recursive: true });
    writeFileSync(join(repo, file), 'fixture\n');
  }
  writeFileSync(join(repo, 'steps.json'), JSON.stringify(STEPS));
  git(repo, 'init', '-q', '-b', 'main');
  git(repo, 'add', '-A');
  return repo;
}

const cli = (repo, ...args) => spawnSync(process.execPath, [CLI, '--root', repo, ...args], { cwd: repo, encoding: 'utf8' });

for (const name of readdirSync(FIXTURES)) {
  test(`fixture ${name}`, () => {
    const repo = fixtureRepo(name);
    const result = cli(repo, '--steps', join(repo, 'steps.json'));
    const expectedFile = join(FIXTURES, name, 'expected.txt');
    const expected = existsSync(expectedFile) ? readFileSync(expectedFile, 'utf8').trim().split('\n').filter(Boolean) : [];
    assert.deepEqual(result.stderr.trim().split('\n').filter(Boolean), expected);
    assert.equal(result.status, expected.length ? 1 : 0, result.stdout);
  });
}

test('--for lists the decisions whose scope matches a file, with id, status, title and file', () => {
  const repo = fixtureRepo('valid');
  const result = cli(repo, '--for', 'src/app/main.ts');
  assert.equal(result.status, 0, result.stderr);
  assert.deepEqual(result.stdout.trim().split('\n'), [
    'old-way\tsuperseded\tThe old way\tdocs/decisions/2026-12-01-old-way.md',
    'new-way\taccepted\tThe new way: with a colon\tdocs/decisions/2026-12-05-new-way.md',
  ]);
});

test('--for a folder lists the decisions that govern a file inside it, and takes an absolute path', () => {
  const repo = fixtureRepo('valid');
  const result = cli(repo, '--for', join(repo, 'src/Modules'));
  assert.deepEqual(result.stdout.trim().split('\n').map((line) => line.split('\t')[0]), ['history', 'new-way']);
});

test('--for a path no decision governs says so and still succeeds', () => {
  const repo = fixtureRepo('valid');
  const result = cli(repo, '--for', 'steps.json');
  assert.equal(result.status, 0);
  assert.equal(result.stdout, '');
  assert.match(result.stderr, /No decision's scope matches steps\.json/);
});

test('an option without its value is a usage error', () => {
  const result = cli(fixtureRepo('valid'), '--for');
  assert.equal(result.status, 2);
  assert.match(result.stderr, /--for needs a value/);
});

test('globs: ** crosses folders, * and ? do not, braces are alternatives, dots are literal', () => {
  assert.ok(matchesGlob('src/**', 'src/a/b/c.cs'));
  assert.ok(matchesGlob('**/*.md', 'README.md'));
  assert.ok(matchesGlob('**/*.md', 'docs/a/b.md'));
  assert.ok(matchesGlob('src/**/x.cs', 'src/x.cs'));
  assert.ok(!matchesGlob('src/*.cs', 'src/a/b.cs'));
  assert.ok(matchesGlob('src/?.cs', 'src/a.cs'));
  assert.ok(!matchesGlob('src/?.cs', 'src/ab.cs'));
  assert.ok(matchesGlob('{a,b}.md', 'b.md'));
  assert.ok(!matchesGlob('a.md', 'aXmd'));
  assert.ok(!matchesGlob('src/*', 'other/src/a'));
  assert.ok(matchesGlob('tests/stryker-*.json', 'tests/stryker-config.json'));
  assert.ok(matchesGlob('src/Modules/*/Bootstrap.Modules.*.Contracts/**', 'src/Modules/Todos/Bootstrap.Modules.Todos.Contracts/A.cs'));
  assert.ok(!matchesGlob('src/Modules/*/Bootstrap.Modules.*.Contracts/**', 'src/Modules/Todos/Bootstrap.Modules.Todos/A.cs'));
  assert.deepEqual(expandBraces('{a,b}/{c,d}.md'), ['a/c.md', 'a/d.md', 'b/c.md', 'b/d.md']);
});

test('the frontmatter subset: null, quoted and plain scalars, lists with quoted commas, and the body after it', () => {
  const { data, body } = parseFrontmatter('---\na: null\nb: "x: \\"y\\""\nc: plain/path.md\nd: []\ne: [one, "t, wo"]\n---\n\n# Title\n');
  assert.deepEqual(data, { a: null, b: 'x: "y"', c: 'plain/path.md', d: [], e: ['one', 't, wo'] });
  assert.equal(body, '\n# Title\n');
  assert.throws(() => parseFrontmatter('---\ne: [one,]\n---\n'), /empty item/);
  assert.throws(() => parseFrontmatter('---\nb: "open\n---\n'), /malformed string/);
  assert.throws(() => parseFrontmatter('---\nnot a pair\n---\n'), /is not "key: value"/);
});
