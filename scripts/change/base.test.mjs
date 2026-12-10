import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, rmSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { changeBase, committedVersions } from './base.mjs';

function repo() {
  const dir = mkdtempSync(join(tmpdir(), 'change-base-'));
  const git = (...args) => {
    const r = spawnSync('git', ['-c', 'user.name=t', '-c', 'user.email=t@example.invalid', '-c', 'commit.gpgsign=false', ...args], { cwd: dir, encoding: 'utf8' });
    assert.equal(r.status, 0, r.stderr);
    return r.stdout.trim();
  };
  const commit = (floor) => {
    writeFileSync(join(dir, 'floors.json'), JSON.stringify({ floor }));
    git('add', '.');
    git('commit', '-q', '-m', `floor ${floor}`);
    return git('rev-parse', 'HEAD');
  };
  git('init', '-q', '-b', 'main');
  return { dir, git, commit };
}

const env = {};

test('without origin/main the base is HEAD, and only HEAD is compared', (t) => {
  const { dir, commit } = repo();
  t.after(() => rmSync(dir, { recursive: true, force: true }));
  commit(90);
  assert.equal(changeBase(dir, env), 'HEAD');
  assert.deepEqual(committedVersions(dir, 'floors.json', env).map((v) => v.where), ['HEAD']);
});

test('on a branch, a floor loosened by a commit of the change is still read at the base', (t) => {
  const { dir, git, commit } = repo();
  t.after(() => rmSync(dir, { recursive: true, force: true }));
  const main = commit(90);
  git('update-ref', 'refs/remotes/origin/main', main);
  git('switch', '-q', '-c', 'change');
  commit(80);
  assert.equal(changeBase(dir, env), main);
  const versions = committedVersions(dir, 'floors.json', env);
  assert.deepEqual(versions.map((v) => JSON.parse(v.text).floor), [80, 90]);
  assert.equal(versions[1].where, `the base of the change (${main.slice(0, 7)})`);
});

test('BASE_REF wins over the merge base, and a base equal to HEAD is read once', (t) => {
  const { dir, git, commit } = repo();
  t.after(() => rmSync(dir, { recursive: true, force: true }));
  const first = commit(90);
  const second = commit(95);
  git('update-ref', 'refs/remotes/origin/main', second);
  assert.equal(changeBase(dir, { BASE_REF: first }), first);
  assert.deepEqual(committedVersions(dir, 'floors.json', env).map((v) => v.where), ['HEAD']);
});
