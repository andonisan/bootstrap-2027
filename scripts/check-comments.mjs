#!/usr/bin/env node
// Comment budget on the diff: the comment lines a change adds are at most 2 plus 10% of the code lines
// it adds. A comment says what the code cannot (an external constraint, a reason); it does not narrate.
// Also: every analyzer suppression in the repository carries its reason on the same line.
// The diff is against BASE_REF, else the merge base with origin/main, else HEAD (the uncommitted change).
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';

const ROOT = join(import.meta.dirname, '..');
const ALLOWANCE = 2;
const RATIO = 0.1;
const CODE = /\.(cs|ts|tsx|mjs|js|css)$/;
const GENERATED = /(\/Migrations\/|\.g\.cs$|\.gen\.ts$)/;
const COMMENT = /^\s*(\/\/|\/\*|\*)/;

const git = (...args) => {
  const r = spawnSync('git', args, { cwd: ROOT, encoding: 'utf8', maxBuffer: 64 << 20 });
  return r.status === 0 ? r.stdout : null;
};

const base = process.env.BASE_REF ?? (git('rev-parse', '--verify', '-q', 'origin/main') ? git('merge-base', 'HEAD', 'origin/main')?.trim() : 'HEAD');

const added = [];
let file = null;
for (const line of (git('diff', '--unified=0', '--no-color', base ?? 'HEAD') ?? '').split('\n')) {
  if (line.startsWith('+++ ')) file = line.slice(6);
  else if (line.startsWith('+') && file) added.push([file, line.slice(1)]);
}
for (const untracked of (git('ls-files', '--others', '--exclude-standard') ?? '').split('\n').filter(Boolean))
  for (const line of readFileSync(join(ROOT, untracked), 'utf8').split('\n')) added.push([untracked, line]);

const counted = added.filter(([name, line]) => CODE.test(name) && !GENERATED.test(name) && line.trim() !== '');
const comments = counted.filter(([, line]) => COMMENT.test(line));
const code = counted.length - comments.length;
const budget = ALLOWANCE + Math.floor(code * RATIO);

const unexplained = [];
for (const name of (git('ls-files', '-co', '--exclude-standard') ?? '').split('\n').filter((f) => f.endsWith('.cs') && !GENERATED.test(f) && existsSync(join(ROOT, f)))) {
  readFileSync(join(ROOT, name), 'utf8').split('\n').forEach((line, i) => {
    const pragma = /#pragma warning disable/.test(line) && !/\/\/\s*\S/.test(line);
    const attribute = /SuppressMessage\(/.test(line) && !/Justification\s*=/.test(line);
    if (pragma || attribute) unexplained.push(`${name}:${i + 1}: ${line.trim()}`);
  });
}
for (const line of unexplained) console.error(`FAIL suppression without a reason on the same line: ${line}`);
if (unexplained.length) process.exitCode = 1;

console.log(`diff against ${base}: ${code} code lines and ${comments.length} comment lines added; budget ${budget}`);
if (comments.length > budget) {
  for (const [name, line] of comments) console.error(`  ${name}: ${line.trim()}`);
  console.error(`FAIL ${comments.length} comment lines over a budget of ${budget}: delete the ones that repeat the code.`);
  process.exit(1);
}
