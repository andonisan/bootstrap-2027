#!/usr/bin/env node
// How often a change to one module also changes another: for each module, the share of the first-parent commits that
// touch it and touch another module too. Report only, with no threshold yet: the history is too short to tell a
// normal share from a bad one (docs/decisions/2026-12-05-module-boundaries.md).
//
//   node scripts/check-module-coupling.mjs [--ref <ref>] [--root <dir>] [--json]
//
// A path belongs to a module when it is under src/Modules/<Module>/ (its Contracts project included), under
// tests/Bootstrap.Modules.<Module>.*, or under tests/<project>/<Module>/ (the unit tests' folder per module).
import { spawnSync } from 'node:child_process';
import { realpathSync } from 'node:fs';
import { resolve } from 'node:path';
import { fileURLToPath } from 'node:url';

/** The module a repository path belongs to, or null. */
export function moduleOf(path, modules) {
  const match = /^src\/Modules\/([^/]+)\//.exec(path)
    ?? /^tests\/Bootstrap\.Modules\.([^./]+)\./.exec(path)
    ?? /^tests\/[^/]+\/([^/]+)\//.exec(path);
  return match && modules.includes(match[1]) ? match[1] : null;
}

/** Per module: the commits that touch it, those that touch another module too, the share, and the other modules. */
export function coupling(commits, modules) {
  return modules.map((module) => {
    const touching = commits.filter((commit) => commit.modules.includes(module));
    const crossing = touching.filter((commit) => commit.modules.length > 1);
    const with_ = Object.fromEntries(modules.filter((other) => other !== module)
      .map((other) => [other, crossing.filter((commit) => commit.modules.includes(other)).length]));
    return { module, commits: touching.length, crossing: crossing.length, share: touching.length ? crossing.length / touching.length : 0, with: with_ };
  });
}

/** The first-parent commits of a ref, each with the modules its changed paths belong to. */
export function commitsOf(root, ref, modules) {
  const r = spawnSync('git', ['log', '--first-parent', '--no-renames', '--name-only', '--format=%x00%H', ref], { cwd: root, encoding: 'utf8', maxBuffer: 64 << 20 });
  if (r.status !== 0) throw new Error(`git log ${ref} failed: ${r.stderr.trim()}`);
  return r.stdout.split('\0').filter((chunk) => chunk.trim()).map((chunk) => {
    const [sha, ...paths] = chunk.trim().split('\n').filter(Boolean);
    return { sha, modules: [...new Set(paths.map((path) => moduleOf(path, modules)).filter(Boolean))].sort() };
  });
}

function modulesAt(root, ref) {
  const r = spawnSync('git', ['ls-tree', '-d', '--name-only', `${ref}:src/Modules`], { cwd: root, encoding: 'utf8' });
  return r.status === 0 ? r.stdout.split('\n').filter(Boolean).sort() : [];
}

function option(argv, name, fallback) {
  const at = argv.indexOf(name);
  return at >= 0 ? argv[at + 1] : fallback;
}

function main(argv) {
  const root = realpathSync(resolve(option(argv, '--root', fileURLToPath(new URL('..', import.meta.url)))));
  const hasMain = spawnSync('git', ['rev-parse', '--verify', '-q', 'main'], { cwd: root }).status === 0;
  const ref = option(argv, '--ref', hasMain ? 'main' : 'HEAD');
  const modules = modulesAt(root, ref);
  const commits = commitsOf(root, ref, modules);
  const report = coupling(commits, modules);
  if (argv.includes('--json')) {
    console.log(JSON.stringify({ ref, commits: commits.length, modules: report }, null, 2));
    return 0;
  }
  console.log(`Module coupling on ${ref}: ${commits.length} first-parent commits, ${commits.filter((c) => c.modules.length).length} touch a module. Report only, no threshold yet.`);
  for (const row of report) {
    const others = Object.entries(row.with).filter(([, n]) => n).map(([other, n]) => `${other} ${n}`).join(', ') || 'none';
    console.log(`  ${row.module.padEnd(16)} ${String(row.crossing).padStart(3)} of ${String(row.commits).padStart(3)} commits also touch another module (${(row.share * 100).toFixed(0)}%): ${others}`);
  }
  return 0;
}

if (process.argv[1] && resolve(process.argv[1]) === fileURLToPath(import.meta.url)) {
  try {
    process.exitCode = main(process.argv.slice(2));
  } catch (error) {
    console.error(`check-module-coupling: ${error.message}`);
    process.exitCode = 2;
  }
}
