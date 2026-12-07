import assert from 'node:assert/strict';
import { test } from 'node:test';
import { assetProblems, configProblems, lockProblems, propsProblems, standInProblems } from '../check-nuget.mjs';

const mapped = '<packageSources>\n    <clear />\n  </packageSources>\n  <packageSourceMapping><packageSource key="nuget.org"><package pattern="*" /></packageSource></packageSourceMapping>';

test('a nuget.config that clears the feeds and maps every package passes', () => {
  assert.deepEqual(configProblems(mapped), []);
});

test('a nuget.config without clear or without a mapping fails, once for each', () => {
  assert.equal(configProblems('<packageSources><add key="x" /></packageSources>').length, 2);
});

test('lock files must be switched on', () => {
  assert.deepEqual(propsProblems('<RestorePackagesWithLockFile>true</RestorePackagesWithLockFile>'), []);
  assert.equal(propsProblems('<PropertyGroup />').length, 1);
});

test('every package is a library or a build package, never both, never neither', () => {
  const props = '<PackageVersion Include="A" Version="1" /><PackageVersion Include="B" Version="1" /><PackageVersion Include="C" Version="1" />';
  const targets = '<BootstrapLibraryPackage Include="A;B" /><BootstrapBuildPackage Include="B" />';
  const problems = assetProblems(props, targets);
  assert.equal(problems.length, 2);
  assert.match(problems[0], /B is both/);
  assert.match(problems[1], /^C: add it/);
});

test('a project without a committed lock file fails', () => {
  assert.deepEqual(lockProblems(['src/A/A.csproj'], new Set(['src/A/packages.lock.json'])), []);
  assert.equal(lockProblems(['src/B/B.csproj'], new Set()).length, 1);
});

test('a stand-in database fails, and PostgreSQL passes', () => {
  assert.deepEqual(standInProblems('<PackageVersion Include="Npgsql.EntityFrameworkCore.PostgreSQL" Version="1" />'), []);
  const problems = standInProblems('<PackageVersion Include="Microsoft.EntityFrameworkCore.InMemory" Version="1" /><PackageVersion Include="Microsoft.EntityFrameworkCore.Sqlite" Version="1" />');
  assert.equal(problems.length, 2);
  assert.match(problems[0], /tests-against-real-infrastructure/);
});
