import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { cpSync, existsSync, mkdirSync, mkdtempSync, readdirSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { sectionsOf } from '../check-practices.mjs';

const FIXTURES = join(import.meta.dirname, 'fixtures');
const CLI = join(import.meta.dirname, '..', 'check-practices.mjs');
const STEPS = ['test-unit', 'practices'];

const git = (cwd, ...args) => {
  const r = spawnSync('git', ['-c', 'user.name=fixture', '-c', 'user.email=fixture@example.invalid', '-c', 'commit.gpgsign=false', ...args], { cwd, encoding: 'utf8' });
  assert.equal(r.status, 0, r.stderr);
};

/** Every file below a folder, as paths relative to it. */
const walk = (dir, prefix = '') => readdirSync(join(dir, prefix), { withFileTypes: true })
  .flatMap((entry) => (entry.isDirectory() ? walk(dir, join(prefix, entry.name)) : [join(prefix, entry.name)]));

/** A git repository with the fixture's files, their `.fixture` suffix dropped, all tracked. */
function fixtureRepo(name) {
  const repo = mkdtempSync(join(tmpdir(), `check-practices-${name}-`));
  const source = join(FIXTURES, name);
  for (const file of walk(source).filter((f) => f.endsWith('.fixture'))) {
    mkdirSync(dirname(join(repo, file)), { recursive: true });
    cpSync(join(source, file), join(repo, file.replace(/\.fixture$/, '')));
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

test('--find answers by rule, by step, by words of the title and by a path its decision governs', () => {
  const repo = fixtureRepo('valid');
  const ids = (text) => cli(repo, '--find', text).stdout.trim().split('\n').filter(Boolean).map((line) => line.split('\t')[0]);
  assert.deepEqual(ids('ABC001'), ['the-new-way']);
  assert.deepEqual(ids('test-unit'), ['the-new-way']);
  assert.deepEqual(ids('as a practice'), ['the-new-way']);
  writeFileSync(join(repo, 'docs/decisions/2026-12-05-new-way.md'), '---\nid: new-way\nstatus: accepted\nscope: ["src/**"]\n---\n\n# The new way\n');
  git(repo, 'add', '-A');
  assert.deepEqual(ids('src/Bootstrap.Analyzers'), ['the-new-way']);
});

test('--find with no answer says so, points at the README and still succeeds', () => {
  const result = cli(fixtureRepo('valid'), '--find', 'CQS999');
  assert.equal(result.status, 0);
  assert.equal(result.stdout, '');
  assert.match(result.stderr, /No practice sheet answers "CQS999"\. Write one: docs\/practices\/README\.md/);
});

test('an option without its value is a usage error', () => {
  const result = cli(fixtureRepo('valid'), '--find');
  assert.equal(result.status, 2);
  assert.match(result.stderr, /--find needs a value/);
});

test('sections: each H2 with the text under it, and nothing before the first', () => {
  assert.deepEqual(sectionsOf('# Title\n\nintro\n\n## One\n\na\n\n## Two\n'), [{ title: 'One', text: '\na\n\n' }, { title: 'Two', text: '\n' }]);
});
