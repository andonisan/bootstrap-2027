#!/usr/bin/env node
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const DAY = /^\d{4}-\d{2}-\d{2}$/;

export const needsRemoveBy = (flag) => (flag.kind ?? 'Release') === 'Release';

export function flagProblems(model, today) {
  const flags = model.featureFlags;
  if (!Array.isArray(flags)) return ['the model has no featureFlags: run node scripts/model.mjs'];
  return flags.flatMap((flag) => {
    const where = `${flag.key} (${flag.at ?? 'unknown place'}, owner ${flag.owner ?? 'none'})`;
    if (!flag.removeBy) return needsRemoveBy(flag) ? [`${where} is a release flag with no remove-by day`] : [];
    if (!DAY.test(flag.removeBy) || Number.isNaN(Date.parse(flag.removeBy))) return [`${where} has a remove-by that is not a day: ${flag.removeBy}`];
    return flag.removeBy < today ? [`${where} was to be removed by ${flag.removeBy}: delete it, or move its day in a commit that says why`] : [];
  });
}

export function flagReport(model, today) {
  const days = (day) => Math.round((Date.parse(day) - Date.parse(today)) / 86_400_000);
  const endpoints = (flag) => (flag.endpoints ?? []).join(', ') || 'no endpoint';
  return (model.featureFlags ?? []).filter((flag) => !flag.removeBy || DAY.test(flag.removeBy))
    .map((flag) => (flag.removeBy
      ? `${flag.key}: remove by ${flag.removeBy}, ${days(flag.removeBy)} days left (${endpoints(flag)})`
      : `${flag.key}: ${flag.kind} flag, kept while its feature is (${endpoints(flag)})`));
}

const HELP = `Release flags are temporary. Every release flag in docs/model/model.json needs a remove-by day, and
the build fails the day after it: delete the flag, or move its day in a commit that says why. Ops,
permission and experiment flags may have a remove-by day, checked the same way. A flag without a kind
is a release flag.

  node scripts/check-flags.mjs     check the flags of docs/model/model.json against today (UTC)
  --model <file>   another model.json (for the tests)
  --today <day>    another today, as YYYY-MM-DD (for the tests)`;

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  const argv = process.argv.slice(2);
  const option = (name) => (argv.includes(name) ? argv[argv.indexOf(name) + 1] : undefined);
  const root = fileURLToPath(new URL('..', import.meta.url));
  const model = JSON.parse(readFileSync(option('--model') ?? join(root, 'docs/model/model.json'), 'utf8'));
  const today = option('--today') ?? new Date().toISOString().slice(0, 10);
  const problems = flagProblems(model, today);
  for (const line of flagReport(model, today)) console.log(line);
  for (const problem of problems) console.error(`FAIL ${problem}`);
  const count = (model.featureFlags ?? []).length;
  if (!problems.length) console.log(`${count} feature ${count === 1 ? 'flag' : 'flags'}, none past its remove-by day and every release flag with one (${today})`);
  process.exitCode = problems.length ? 1 : 0;
}
