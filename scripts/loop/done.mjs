#!/usr/bin/env node
import { mkdirSync, renameSync, rmSync, writeFileSync } from 'node:fs';
import { DONE_SCHEMA, doneFile, issueDir, parseIssue, validate } from './lib.mjs';
import { excuseTable, explain } from './excuses.mjs';
import { CONTRACTS, contractProblems, stageHelp } from './stages.mjs';

export function record(argv, now = new Date()) {
  const [stage, issueText, outcome, ...rest] = argv;
  const done = { version: 1, stage, issue: parseIssue(issueText), outcome, evidence: [], at: now.toISOString() };
  for (let i = 0; i < rest.length; i += 2) {
    const [flag, value] = [rest[i], rest[i + 1]];
    if (value === undefined) throw new Error(`${flag} needs a value`);
    if (flag === '--reason') done.reason = value;
    else if (flag === '--problem') (done.problems ??= []).push(value);
    else if (['--passed', '--failed', '--not-run'].includes(flag)) done.evidence.push({ command: value, result: flag.slice(2) });
    else if (flag === '--propose') {
      const [type, file] = value.split('=');
      (done.proposals ??= []).push({ type, file });
    } else throw new Error(`unknown option ${flag}`);
  }
  return done;
}

const HELP = `Writes the done record a stage of the issue loop ends with. Refuses a record the schema does not accept, and one whose stage did not write what it must.

  node scripts/loop/done.mjs <stage> --help    what the stage reads, what it writes and how it ends (${Object.keys(CONTRACTS).join(', ')})
  node scripts/loop/done.mjs --excuses         the excuses for skipping a part of a stage, their answers and what refuses each, as Markdown

  node scripts/loop/done.mjs <stage> <issue> <outcome> [--reason <text>] [--problem <text>]...
    [--passed <command>]... [--failed <command>]... [--not-run <command>]... [--propose <type>=<file>]...`;

if (import.meta.main) {
  if (process.argv[2] === '--excuses') {
    console.log(excuseTable());
    process.exit(0);
  }
  if (process.argv.includes('--help')) {
    console.log(CONTRACTS[process.argv[2]] ? stageHelp(process.argv[2]) : HELP);
    process.exit(0);
  }
  try {
    const done = record(process.argv.slice(2));
    mkdirSync(issueDir(done.issue), { recursive: true });
    const target = doneFile(done.stage, done.issue);
    const draft = `${target}.draft`;
    writeFileSync(draft, `${JSON.stringify(done, null, 2)}\n`);
    const { ok, why } = validate(DONE_SCHEMA, draft);
    if (!ok) rmSync(draft);
    if (!ok) throw new Error(`the record does not match .agents/schemas/done.v1.json:\n${why}`);
    const unmet = contractProblems(done, issueDir(done.issue));
    if (unmet.length) rmSync(draft);
    if (unmet.length) throw new Error([`${done.stage} is not done:`, ...unmet.map((problem) => `  ${problem}`), ...explain(done.stage, unmet), `  node scripts/loop/done.mjs ${done.stage} --help says what the stage writes`].join('\n'));
    renameSync(draft, target);
    console.log(`wrote ${target}: ${done.outcome}`);
  } catch (error) {
    console.error(`done.mjs: ${error.message}`);
    process.exit(1);
  }
}
