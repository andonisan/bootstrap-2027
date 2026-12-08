import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdirSync, mkdtempSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { dirname, join } from 'node:path';
import { test } from 'node:test';
import { appHostResources, checkFacts, pinnedVersions } from '../facts.mjs';

const STEPS = ['test-unit', 'model', 'decisions'];
const pins = new Map([
  ['polly.core', { versions: new Set(['8.7.0']), sources: new Set(['Directory.Packages.props']) }],
  ['typescript', { versions: new Set(['7.0.2', '6.0.3']), sources: new Set(['apps/web/package.json', 'scripts/verify.mjs']) }],
  ['@vitejs/plugin-react', { versions: new Set(['6.3.0']), sources: new Set(['apps/web/package.json']) }],
]);
const resources = { names: new Set(['postgres', 'bootstrap', 'mailpit', 'api']), methods: new Set(['Postgres', 'Database', 'MailPit', 'DotnetProject']) };
const facts = (text, options = {}) => checkFacts(text, { steps: STEPS, pins, resources, ...options });

test('steps: a backticked id before "step" or "steps" and the id after --step must be a step of verify.mjs --list', () => {
  assert.deepEqual(facts('The `model` step and the `test-unit` and `decisions` steps.'), []);
  assert.deepEqual(facts('The `lint` step fails.'), ['line 1: the step `lint` is not a step of node scripts/verify.mjs --list']);
  assert.deepEqual(facts('The `model`, `lint` and `decisions` steps.'), ['line 1: the step `lint` is not a step of node scripts/verify.mjs --list']);
  assert.deepEqual(facts('Run `node scripts/verify.mjs --step lint`.'), ['line 1: --step lint names no step of node scripts/verify.mjs --list']);
  assert.deepEqual(facts('Run `node scripts/verify.mjs --step <id>`.'), []);
});

test('steps: "a `x` step" is a kind of step of another tool, and a line that says what was removed is history', () => {
  assert.deepEqual(facts('Conductor routes with a `script` step.'), []);
  assert.deepEqual(facts('- **Removed.** The `observability` step of `aspire do ci`.'), []);
});

test('resources: a backticked name before or after "resource" and the name an Add call declares exist in AppHost.cs', () => {
  assert.deepEqual(facts('The `mailpit` resource, and resource `postgres`.'), []);
  assert.deepEqual(facts('The `db` resource.'), ['line 1: the resource `db` is not declared in AppHost.cs (postgres, bootstrap, mailpit, api)']);
  assert.deepEqual(facts('builder.AddPostgres("postgres").AddDatabase("bootstrap");'), []);
  assert.deepEqual(facts('builder.AddPostgres("sqlserver");'), ['line 1: the resource `sqlserver` is not declared in AppHost.cs (postgres, bootstrap, mailpit, api)']);
  assert.deepEqual(facts('The `db` resource.', { resources: null }), []);
});

test('resources: `sql` used as a resource fails even without an AppHost, and the words sql server in a command do not', () => {
  const sql = '`sql` is no resource: the AppHost declares `postgres` and its database `bootstrap`';
  assert.deepEqual(facts('sql.WithChaosPauseCommands();', { resources: null }), [`line 1: ${sql}`]);
  assert.deepEqual(facts('api.WithReference(sql);', { resources: null }), [`line 1: ${sql}`]);
  assert.deepEqual(facts('Pause `sql` from the dashboard.', { resources: null }), [`line 1: ${sql}`]);
  assert.deepEqual(facts('`git grep -i "sql server"` finds only the history. A ```sql fence, an `init.sql` file and the handler\'s SQL.'), []);
});

test('history: SQL Server, SqlException and SqlClient only in a decision that supersedes another, or in the title of a linked decision', () => {
  const left = (word) => `line 1: "${word}" names the database the repository left; only a decision that supersedes another tells that history`;
  assert.deepEqual(facts('A `SqlException` on SQL Server.'), [left('SqlException'), left('SQL Server')]);
  assert.deepEqual(facts('A `SqlException` on SQL Server.', { history: true }), []);
  assert.deepEqual(facts('Since [PostgreSQL instead of SQL Server](2026-12-06-postgresql-instead-of-sql-server.md), roles.'), []);
  assert.deepEqual(facts('An `NpgsqlException` may pass.'), []);
});

test('versions: a pinned package written with a version must say the pinned one, its prefix, or one of its pins', () => {
  assert.deepEqual(facts('Polly.Core 8.7.0, Polly.Core 8.7, TypeScript 6.0.3 and `@vitejs/plugin-react` 6.3.0.'), []);
  assert.deepEqual(facts('Polly.Core 8.6.0 is pinned.'), ['line 1: "Polly.Core 8.6.0" is not the pinned 8.7.0 (Directory.Packages.props): write that version, or none']);
  assert.deepEqual(facts('`@vitejs/plugin-react`@6.2.1.'), ['line 1: "@vitejs/plugin-react 6.2.1" is not the pinned 6.3.0 (apps/web/package.json): write that version, or none']);
  assert.deepEqual(facts('TypeScript 5.9.2'), ['line 1: "TypeScript 5.9.2" is not the pinned 7.0.2 or 6.0.3 (apps/web/package.json, scripts/verify.mjs): write that version, or none']);
});

test('versions: a NuGet-shaped package nothing pins may carry a version only in a decision that supersedes another', () => {
  assert.deepEqual(facts('Microsoft.Data.SqlClient 7.1.1 ignored the token.', { history: true }), []);
  assert.deepEqual(facts('Microsoft.Data.Sqlite 9.0.1 reads it.'), ['line 1: "Microsoft.Data.Sqlite 9.0.1" is a version of a package the repository does not pin: remove the version']);
  assert.deepEqual(facts('Conductor 0.1.50 was a day old, pinned at 0.1.47; WCAG 2.2 and OAuth 2.0.'), []);
});

test('the line numbers count from the offset of the body', () => {
  assert.deepEqual(facts('\n\nThe `lint` step.', { offset: 12 }), ['line 15: the step `lint` is not a step of node scripts/verify.mjs --list']);
});

const git = (cwd, ...args) => {
  const r = spawnSync('git', ['-c', 'user.name=fixture', '-c', 'user.email=fixture@example.invalid', ...args], { cwd, encoding: 'utf8' });
  assert.equal(r.status, 0, r.stderr);
};

function repoWith(files) {
  const repo = mkdtempSync(join(tmpdir(), 'facts-'));
  for (const [file, text] of Object.entries(files)) {
    mkdirSync(dirname(join(repo, file)), { recursive: true });
    writeFileSync(join(repo, file), text);
  }
  git(repo, 'init', '-q', '-b', 'main');
  git(repo, 'add', '-A');
  return repo;
}

test('the pins come from Directory.Packages.props, the dotnet tools, the package.json files and the name@version of the scripts', () => {
  const repo = repoWith({
    'Directory.Packages.props': '<Project><ItemGroup><PackageVersion Include="Polly.Core" Version="8.7.0" /></ItemGroup></Project>',
    '.config/dotnet-tools.json': JSON.stringify({ tools: { 'dotnet-ef': { version: '11.0.0' } } }),
    'package.json': JSON.stringify({ devDependencies: { ajv: '8.20.0' } }),
    'apps/web/package.json': JSON.stringify({ dependencies: { react: '^19.3.1' }, devDependencies: { typescript: '7.0.2' } }),
    'scripts/verify.mjs': "const NPX = ['typescript@6.0.3', 'aislop@0.24.0'];",
  });
  const found = pinnedVersions(repo);
  assert.deepEqual([...found.keys()].sort(), ['aislop', 'ajv', 'dotnet-ef', 'polly.core', 'react', 'typescript']);
  assert.deepEqual([...found.get('typescript').versions], ['7.0.2', '6.0.3']);
  assert.deepEqual([...found.get('react').versions], ['19.3.1']);
});

test('the resources and the Add methods come from each AppHost.cs, and a repository without one has none', () => {
  const repo = repoWith({ 'src/App.AppHost/AppHost.cs': 'var db = builder.AddPostgres("postgres").AddDatabase("bootstrap");\nbuilder.AddParameter("secret", true);' });
  const found = appHostResources(repo);
  assert.deepEqual([...found.names], ['postgres', 'bootstrap', 'secret']);
  assert.deepEqual([...found.methods], ['Postgres', 'Database', 'Parameter']);
  assert.equal(appHostResources(repoWith({ 'README.md': 'none' })), null);
});
