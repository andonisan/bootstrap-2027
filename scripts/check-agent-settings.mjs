#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { existsSync, readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { PROTECTED } from './loop/publish.mjs';

const HELP = `The agent's settings deny what a person changes and what cannot be undone, and stop it while a check fails.

  node scripts/check-agent-settings.mjs

Over .claude/settings.json:
  - every tracked file that judges a change (PROTECTED in scripts/loop/publish.mjs) is under an Edit deny rule,
    and every Edit deny rule covers at least one of them and nothing else;
  - every command in IRREVERSIBLE, one a single mistake cannot undo, has its Bash deny rule;
  - the Stop hook runs scripts/agent/stop.mjs.
An Edit rule is read as Claude Code reads it in project settings: /path from the repository root,
** across folders, * within one, and a rule that names a folder covers what is under it.
Exit 0 clear, 1 findings.`;

export const IRREVERSIBLE = [
  'Bash(git * --hard*)',
  'Bash(git * --force*)',
  'Bash(git push -f*)',
  'Bash(git push * -f*)',
  'Bash(git clean *)',
  'Bash(git checkout -- *)',
  'Bash(git restore *)',
  'Bash(git stash drop *)',
  'Bash(git stash clear *)',
  'Bash(git branch -D *)',
  'Bash(gh pr merge *)',
  'Bash(gh api *merge*)',
];
export const STOP_HOOK = 'scripts/agent/stop.mjs';

const EDIT = /^Edit\((\/[^)]+)\)$/;

function segmentMatches(pattern, name) {
  const [first, ...rest] = pattern.split('*');
  if (!rest.length) return pattern === name;
  if (!name.startsWith(first)) return false;
  let at = first.length;
  for (const [i, part] of rest.entries()) {
    if (i === rest.length - 1) return name.length - part.length >= at && name.endsWith(part);
    const found = name.indexOf(part, at);
    if (found < 0) return false;
    at = found + part.length;
  }
  return true;
}

function prefixMatches(pattern, segments) {
  if (!pattern.length) return true;
  const [head, ...tail] = pattern;
  if (head === '**') return segments.some((_, i) => prefixMatches(tail, segments.slice(i))) || prefixMatches(tail, []);
  return segments.length > 0 && segmentMatches(head, segments[0]) && prefixMatches(tail, segments.slice(1));
}

export function editRuleMatches(rule, path) {
  const glob = EDIT.exec(rule)?.[1];
  if (!glob) return false;
  return prefixMatches(glob.slice(1).split('/'), path.split('/'));
}

export function findings(settings, tracked, isProtected = (path) => PROTECTED.some((p) => p.test(path))) {
  const out = [];
  const deny = settings?.permissions?.deny ?? [];
  const edits = deny.filter((rule) => rule.startsWith('Edit('));
  for (const rule of edits) {
    if (!EDIT.test(rule)) {
      out.push(`${rule}: an Edit deny rule here starts with / (the repository root) and has no other form`);
      continue;
    }
    const covered = tracked.filter((path) => editRuleMatches(rule, path));
    if (!covered.length) out.push(`${rule} covers no tracked file: remove it, or the file it meant moved`);
    for (const path of covered.filter((p) => !isProtected(p)))
      out.push(`${rule} covers ${path}, which PROTECTED in scripts/loop/publish.mjs does not hold: add it there or narrow the rule`);
  }
  for (const path of tracked.filter(isProtected))
    if (!edits.some((rule) => editRuleMatches(rule, path)))
      out.push(`${path} judges a change (PROTECTED) and no Edit deny rule covers it`);
  for (const rule of IRREVERSIBLE)
    if (!deny.includes(rule)) out.push(`${rule} is missing from permissions.deny: that command cannot be undone`);
  const stop = (settings?.hooks?.Stop ?? []).flatMap((group) => group.hooks ?? []);
  if (!stop.some((hook) => hook.type === 'command' && hook.command?.includes(STOP_HOOK)))
    out.push(`hooks.Stop has no command that runs ${STOP_HOOK}`);
  return out;
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  const root = fileURLToPath(new URL('..', import.meta.url));
  const file = join(root, '.claude/settings.json');
  if (!existsSync(file)) {
    console.error('.claude/settings.json is missing');
    process.exit(1);
  }
  const ls = spawnSync('git', ['ls-files', '-z', '-co', '--exclude-standard'], { cwd: root, encoding: 'utf8' });
  if (ls.status !== 0) {
    console.error(`git ls-files failed: ${ls.stderr}`);
    process.exit(1);
  }
  const tracked = ls.stdout.split('\0').filter((path) => path && existsSync(join(root, path)));
  const found = findings(JSON.parse(readFileSync(file, 'utf8')), tracked);
  for (const line of found) console.error(line);
  if (found.length) process.exit(1);
  console.log(`agent-settings: ${tracked.filter((p) => PROTECTED.some((r) => r.test(p))).length} protected files under Edit deny rules, ${IRREVERSIBLE.length} irreversible commands denied, Stop hook set`);
}
