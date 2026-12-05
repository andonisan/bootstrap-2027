import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { commitsOf, coupling, moduleOf } from '../check-module-coupling.mjs';

const MODULES = ['Notifications', 'Todos'];
const CLI = join(import.meta.dirname, '..', 'check-module-coupling.mjs');

const git = (cwd, ...args) => {
  const r = spawnSync('git', ['-c', 'user.name=fixture', '-c', 'user.email=fixture@example.invalid', '-c', 'commit.gpgsign=false', ...args], { cwd, encoding: 'utf8' });
  assert.equal(r.status, 0, r.stderr);
};

/** A repository whose commits change the given paths, one commit per list. */
function repoWith(commits) {
  const repo = mkdtempSync(join(tmpdir(), 'coupling-'));
  git(repo, 'init', '-q', '-b', 'main');
  commits.forEach((paths, index) => {
    for (const path of paths) {
      mkdirSync(dirname(join(repo, path)), { recursive: true });
      writeFileSync(join(repo, path), `${index}\n`);
    }
    git(repo, 'add', '-A');
    git(repo, 'commit', '-q', '-m', `commit ${index}`);
  });
  return repo;
}

test('a path belongs to the module of its source, its Contracts, its functional tests or its unit test folder', () => {
  assert.equal(moduleOf('src/Modules/Todos/Bootstrap.Modules.Todos/Domain/TodoItem.cs', MODULES), 'Todos');
  assert.equal(moduleOf('src/Modules/Todos/Bootstrap.Modules.Todos.Contracts/TodoItemCompleted.cs', MODULES), 'Todos');
  assert.equal(moduleOf('tests/Bootstrap.Modules.Notifications.FunctionalTests/ApiFixture.cs', MODULES), 'Notifications');
  assert.equal(moduleOf('tests/Bootstrap.UnitTests/Todos/TodoItemTests.cs', MODULES), 'Todos');
  assert.equal(moduleOf('tests/Bootstrap.UnitTests/Messaging/OutboxProcessorTests.cs', MODULES), null);
  assert.equal(moduleOf('src/Bootstrap.BuildingBlocks/Messaging/OutboxMessage.cs', MODULES), null);
});

test('the share counts the commits that touch a module and another one, over all that touch it', () => {
  const report = coupling([
    { modules: ['Todos'] },
    { modules: ['Notifications', 'Todos'] },
    { modules: ['Todos'] },
    { modules: [] },
  ], MODULES);
  assert.deepEqual(report, [
    { module: 'Notifications', commits: 1, crossing: 1, share: 1, with: { Todos: 1 } },
    { module: 'Todos', commits: 3, crossing: 1, share: 1 / 3, with: { Notifications: 1 } },
  ]);
});

test('the commits of a repository and the CLI report', () => {
  const repo = repoWith([
    ['src/Modules/Todos/a.cs', 'src/Modules/Notifications/b.cs'],
    ['src/Modules/Todos/Bootstrap.Modules.Todos.Contracts/c.cs', 'tests/Bootstrap.UnitTests/Todos/d.cs'],
    ['README.md'],
  ]);
  assert.deepEqual(commitsOf(repo, 'main', MODULES).map((commit) => commit.modules), [[], ['Todos'], ['Notifications', 'Todos']]);
  const r = spawnSync(process.execPath, [CLI, '--root', repo, '--json'], { encoding: 'utf8' });
  assert.equal(r.status, 0, r.stderr);
  const json = JSON.parse(r.stdout);
  assert.equal(json.commits, 3);
  assert.deepEqual(json.modules.map((m) => [m.module, m.crossing, m.commits]), [['Notifications', 1, 1], ['Todos', 1, 2]]);
});
