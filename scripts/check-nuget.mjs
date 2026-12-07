#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';

const INCLUDE = /<([\w.]+)\s+Include="([^"]+)"/g;

const items = (xml, element) => [...xml.matchAll(INCLUDE)]
  .filter((m) => m[1] === element)
  .flatMap((m) => m[2].split(';')).map((name) => name.trim()).filter(Boolean);

export function configProblems(nugetConfig) {
  const problems = [];
  if (!/<packageSources>\s*<clear\s*\/>/.test(nugetConfig)) problems.push('nuget.config: <packageSources> does not start with <clear />, so a machine-wide feed could serve a package');
  if (!/<packageSourceMapping>[\s\S]*<package pattern="\*"\s*\/>[\s\S]*<\/packageSourceMapping>/.test(nugetConfig)) problems.push('nuget.config: no <packageSourceMapping> that maps every package to a source');
  return problems;
}

export function propsProblems(buildProps) {
  return /<RestorePackagesWithLockFile>true<\/RestorePackagesWithLockFile>/.test(buildProps)
    ? []
    : ['Directory.Build.props: RestorePackagesWithLockFile is not true, so no packages.lock.json is written'];
}

export function assetProblems(packagesProps, buildTargets) {
  const libraries = new Set(items(buildTargets, 'BootstrapLibraryPackage'));
  const build = new Set(items(buildTargets, 'BootstrapBuildPackage'));
  const problems = [...libraries].filter((name) => build.has(name))
    .map((name) => `Directory.Build.targets: ${name} is both a library and a build package`);
  for (const name of items(packagesProps, 'PackageVersion'))
    if (!libraries.has(name) && !build.has(name))
      problems.push(`${name}: add it to BootstrapLibraryPackage (compile and runtime assets only) or to BootstrapBuildPackage (its build or analyzer assets are used) in Directory.Build.targets`);
  return problems;
}

export const STAND_IN_DATABASES = ['Microsoft.EntityFrameworkCore.InMemory', 'Microsoft.EntityFrameworkCore.Sqlite'];

export function standInProblems(packagesProps) {
  return items(packagesProps, 'PackageVersion')
    .filter((name) => STAND_IN_DATABASES.includes(name))
    .map((name) => `${name}: tests run against PostgreSQL, never a stand-in database (why: docs/practices/tests-against-real-infrastructure.md)`);
}

export function lockProblems(projects, tracked) {
  return projects.map((project) => join(dirname(project), 'packages.lock.json'))
    .filter((lock) => !tracked.has(lock))
    .map((lock) => `${lock} is not committed: run dotnet restore and commit it`);
}

const HELP = `What NuGet packages may do here, and where they come from: nuget.config clears the machine's feeds and
maps every package to nuget.org; every project commits a packages.lock.json, which the api-restore step
restores with --locked-mode; and every package of Directory.Packages.props is either a library, given
compile and runtime assets only, or a build package whose build or analyzer assets the build uses, in
Directory.Build.targets. No package is a stand-in database (EF Core InMemory or Sqlite): tests run against
PostgreSQL.

  node scripts/check-nuget.mjs`;

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  const root = fileURLToPath(new URL('..', import.meta.url));
  const read = (file) => (existsSync(join(root, file)) ? readFileSync(join(root, file), 'utf8') : '');
  const files = spawnSync('git', ['ls-files', '-co', '--exclude-standard'], { cwd: root, encoding: 'utf8' }).stdout.split('\n').filter(Boolean);
  const tracked = new Set(spawnSync('git', ['ls-files'], { cwd: root, encoding: 'utf8' }).stdout.split('\n').filter(Boolean));
  const projects = files.filter((file) => file.endsWith('.csproj') && existsSync(join(root, file)));
  const problems = [
    ...configProblems(read('nuget.config')),
    ...propsProblems(read('Directory.Build.props')),
    ...assetProblems(read('Directory.Packages.props'), read('Directory.Build.targets')),
    ...standInProblems(read('Directory.Packages.props')),
    ...lockProblems(projects, tracked),
  ];
  for (const problem of problems) console.error(`FAIL ${problem}`);
  console.log(`nuget: ${projects.length} projects, ${problems.length} problems`);
  process.exit(problems.length ? 1 : 0);
}
