#!/usr/bin/env node
import { existsSync, mkdirSync, readFileSync, renameSync } from 'node:fs';
import { join } from 'node:path';
import { DONE_SCHEMA, doneFile, issueDir, parseIssue, validate } from './lib.mjs';

export function readDone(stage, issue, root = process.cwd()) {
  const file = doneFile(stage, issue, root);
  if (!existsSync(file)) return { outcome: 'missing', reason: `the ${stage} agent ended without writing ${file}` };
  const { ok, why } = validate(DONE_SCHEMA, file);
  const history = join(issueDir(issue, root), 'history');
  mkdirSync(history, { recursive: true });
  const kept = join(history, `${stage}-${Date.now()}.done.json`);
  renameSync(file, kept);
  if (!ok) return { outcome: 'invalid', reason: `${kept} does not match the schema: ${why}` };
  const done = JSON.parse(readFileSync(kept, 'utf8'));
  if (done.stage !== stage || done.issue !== issue)
    return { outcome: 'invalid', reason: `${kept} is a record of ${done.stage} #${done.issue}, not of ${stage} #${issue}` };
  return { outcome: done.outcome, reason: done.reason ?? '', problems: done.problems ?? [], proposals: done.proposals ?? [], record: kept };
}

const HELP = `The deterministic step after each agent: reads the stage's done record, checks it against the schema,
and prints one JSON object the flow routes on. A record is read once: it moves to .loop/<issue>/history/,
so a later pass of the same stage cannot reuse an earlier answer.

  node scripts/loop/read-done.mjs <stage> <issue>`;

if (import.meta.main) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  const [stage, issue] = process.argv.slice(2);
  console.log(JSON.stringify(readDone(stage, parseIssue(issue))));
}
