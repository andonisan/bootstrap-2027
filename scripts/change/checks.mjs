// The change checks: what a diff from a base commit to a head commit did to the tests and where it
// landed. Each check answers { status, findings, why }, with status clear, findings, unknown
// (could not tell) or not-applicable.
import { spawnSync } from 'node:child_process';
import { isTest, language, SKIP_PATTERNS, testsIn } from './inventory.mjs';

const ENV = { ...process.env, LC_ALL: 'C' };

export function gitIn(cwd) {
  return (...args) => {
    const r = spawnSync('git', args, { cwd, env: ENV, encoding: 'utf8', maxBuffer: 256 << 20 });
    if (r.status !== 0) throw new Error(`git ${args.join(' ')}: ${r.stderr.trim()}`);
    return r.stdout;
  };
}

export function changes(git, base, head) {
  const fields = git('diff', '--name-status', '-M', '-z', base, head).split('\0').filter(Boolean);
  const list = [];
  for (let i = 0; i < fields.length; ) {
    const status = fields[i];
    const renamed = /^[RC]/.test(status);
    const old = fields[i + 1];
    list.push({ status: status[0], old, path: renamed ? fields[i + 2] : old });
    i += renamed ? 3 : 2;
  }
  return list;
}

function segmentMatches(glob, name) {
  if (!glob.length) return !name.length;
  if (glob[0] === '*') return [...Array(name.length + 1).keys()].some((i) => segmentMatches(glob.slice(1), name.slice(i)));
  return name.length > 0 && (glob[0] === '?' || glob[0] === name[0]) && segmentMatches(glob.slice(1), name.slice(1));
}

function segmentsMatch(globs, names) {
  if (!globs.length) return true;
  if (globs[0] === '**') return [...Array(names.length + 1).keys()].some((i) => segmentsMatch(globs.slice(1), names.slice(i)));
  return names.length > 0 && segmentMatches(globs[0], names[0]) && segmentsMatch(globs.slice(1), names.slice(1));
}

// A seam line matches a path, a folder and everything under it, or a glob: `*` and `?` within a folder, `**` across folders.
export const seamLine = (line) => {
  const globs = line.replace(/\/+$/, '').split('/');
  return (path) => segmentsMatch(globs, path.split('/'));
};

export function parseSeam(text) {
  return text.split('\n').map((line) => line.replace(/#.*$/, '').trim()).filter(Boolean).map(seamLine);
}

const inSeam = (seam, path) => seam.some((matches) => matches(path));
const found = (findings, why) => ({ status: findings.length ? 'findings' : 'clear', findings, why });

export function testsTouched(diff, seam) {
  const touched = diff.filter((c) => c.status !== 'A' && isTest(c.old));
  if (!seam) return found(touched.map((c) => `existing test ${c.status}: ${c.old}`), 'no seam declared, so no existing test may change');
  const outside = touched.filter((c) => !inSeam(seam, c.old));
  return found(outside.map((c) => `existing test ${c.status} outside the seam: ${c.old}`), `${touched.length} existing test files changed`);
}

export function outOfSeam(diff, seam) {
  if (!seam) return { status: 'not-applicable', findings: [], why: 'no seam declared (--seam)' };
  const paths = [...new Set(diff.flatMap((c) => [c.old, c.path]))];
  return found(paths.filter((p) => !inSeam(seam, p)).map((p) => `undeclared: ${p}`), `${paths.length} paths against ${seam.length} seam lines`);
}

export function testsLostOrSkipped(git, diff, base, head) {
  const findings = [];
  const unread = [];
  const before = new Set();
  const after = new Set();
  const show = (rev, path) => git('show', `${rev}:${path}`);
  for (const c of diff.filter((d) => isTest(d.old) || isTest(d.path))) {
    if (c.status !== 'A') {
      const tests = testsIn(c.old, show(base, c.old));
      if (tests) tests.forEach((t) => before.add(t));
      else unread.push(c.old);
    }
    if (c.status === 'D') continue;
    for (const t of testsIn(c.path, show(head, c.path)) ?? []) after.add(t);
    const patterns = SKIP_PATTERNS[language(c.path)] ?? [];
    for (const line of addedLines(git, base, head, c.path))
      if (patterns.some((p) => p.test(line))) findings.push(`skip added in ${c.path}: ${line.trim()}`);
  }
  for (const t of before) if (!after.has(t)) findings.push(`lost test: ${t}`);
  if (unread.length && !findings.length)
    return { status: 'unknown', findings: [], why: `test names not read in: ${unread.join(', ')}` };
  return found(findings, `${before.size} tests at the base in the changed files, ${after.size} at the head`);
}

function addedLines(git, base, head, path) {
  return git('diff', '-U0', '--no-color', base, head, '--', path)
    .split('\n')
    .filter((line) => line.startsWith('+') && !line.startsWith('+++'))
    .map((line) => line.slice(1));
}

export const CHECKS = ['tests-touched', 'tests-lost-or-skipped', 'out-of-seam'];

export function runChecks({ cwd, base, head = 'HEAD', seamText = null, only = CHECKS }) {
  const git = gitIn(cwd);
  const baseSha = git('rev-parse', '--verify', '-q', `${base}^{commit}`).trim();
  const headSha = git('rev-parse', '--verify', '-q', `${head}^{commit}`).trim();
  const diff = changes(git, baseSha, headSha);
  const seam = seamText === null ? null : parseSeam(seamText);
  const all = {
    'tests-touched': () => testsTouched(diff, seam),
    'tests-lost-or-skipped': () => testsLostOrSkipped(git, diff, baseSha, headSha),
    'out-of-seam': () => outOfSeam(diff, seam),
  };
  const results = Object.fromEntries(only.map((id) => [id, all[id]()]));
  return { base: baseSha, head: headSha, files: diff.length, results };
}
