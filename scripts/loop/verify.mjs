#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, mkdirSync, openSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { issueDir, parseIssue, withoutCredentials } from './lib.mjs';

const CHECK_CHANGE = join(import.meta.dirname, '..', 'check-change.mjs');

export function verify({ issue, base, command, root = process.cwd(), env = process.env }) {
  const dir = issueDir(issue, root);
  mkdirSync(dir, { recursive: true });
  const log = join(dir, 'verify.log');
  const out = openSync(log, 'w');
  const clean = { ...withoutCredentials(env, { keepModel: false }), CI: '1' };
  const [program, ...args] = command.split(/\s+/).filter(Boolean);
  const ci = spawnSync(program, args, { cwd: root, env: clean, stdio: ['ignore', out, out] });
  const seam = join(dir, 'seam.txt');
  const change = existsSync(seam)
    ? spawnSync(process.execPath, [CHECK_CHANGE, '--base', base, '--seam', seam, '--json'], { cwd: root, env: clean, encoding: 'utf8' })
    : null;
  const report = change?.status <= 2 && change.stdout ? JSON.parse(change.stdout) : null;
  const why = [
    ci.status === 0 ? `\`${command}\` passed` : `\`${command}\` failed (exit ${ci.status ?? ci.error?.code}), see ${log}`,
    change === null ? 'no seam: the plan did not write seam.txt' : change.status === 0 ? 'the change checks are clear' : `the change checks answered ${change.status === 1 ? 'findings' : 'could not tell'}`,
  ].join('; ');
  const result = { outcome: ci.status === 0 && change?.status === 0 ? 'green' : 'red', why, log, change: report?.results ?? null };
  writeFileSync(join(dir, 'verify.json'), `${JSON.stringify(result, null, 2)}\n`);
  return result;
}

const HELP = `The loop's verify step. No agent: it runs the repository's checks and the change checks against the base,
with no credential in the environment, and prints one JSON object the flow routes on.

  node scripts/loop/verify.mjs <issue> <base> [<command>]   (aspire do ci by default; split on spaces, no shell)`;

if (import.meta.main) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  const [issue, base, command = 'aspire do ci'] = process.argv.slice(2);
  console.log(JSON.stringify(verify({ issue: parseIssue(issue), base, command })));
}
