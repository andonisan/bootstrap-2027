#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { mkdirSync, readFileSync, writeFileSync } from 'node:fs';
import { join } from 'node:path';
import { issueDir, parseIssue } from './lib.mjs';

const FIELDS = 'number,title,body,labels,comments,url,state';

export function readIssue(issue, from) {
  if (from) return JSON.parse(readFileSync(from, 'utf8'));
  const gh = spawnSync('gh', ['issue', 'view', String(issue), '--json', FIELDS], { encoding: 'utf8' });
  if (gh.status !== 0) throw new Error(`gh issue view ${issue}: ${gh.stderr?.trim() || gh.error?.message}`);
  return JSON.parse(gh.stdout);
}

const HELP = `The loop's context step: the one read of the tracker, with the person's credential, before any agent runs.

  node scripts/loop/context.mjs <issue> [--from <issue.json>]`;

if (import.meta.main) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  try {
    const [issueText, flag, from] = process.argv.slice(2);
    const issue = parseIssue(issueText);
    const data = readIssue(issue, flag === '--from' ? from : null);
    if (data.number !== issue) throw new Error(`the issue read is #${data.number}, not #${issue}`);
    mkdirSync(issueDir(issue), { recursive: true });
    writeFileSync(join(issueDir(issue), 'issue.json'), `${JSON.stringify(data, null, 2)}\n`);
    console.log(`wrote .loop/${issue}/issue.json: ${data.title}`);
  } catch (error) {
    console.error(`context.mjs: ${error.message}`);
    process.exit(1);
  }
}
