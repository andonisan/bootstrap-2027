#!/usr/bin/env node
// Release flags are temporary. Every release flag of the catalog, as docs/model/model.json holds it (the `model` step
// fails when that file differs from the code), needs a remove-by day, and the build fails the day after it: the flag is
// deleted, or its day is moved in a commit that says why. Ops and permission flags live as long as the feature they
// switch, and an experiment as long as its decision (docs/decisions/2026-12-06-flags-managed-from-a-screen.md): a
// remove-by day is optional for them, and checked the same way when they have one. A flag without a kind is a release
// flag, as every flag was before kinds.
//
//   node scripts/check-flags.mjs                 check the flags of docs/model/model.json against today (UTC)
//   --model <file>   another model.json (for the tests)
//   --today <day>    another today, as YYYY-MM-DD (for the tests)
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { fileURLToPath } from 'node:url';

const DAY = /^\d{4}-\d{2}-\d{2}$/;

/** Whether a flag must have a remove-by day: a release flag, or one from before kinds. */
export const needsRemoveBy = (flag) => (flag.kind ?? 'Release') === 'Release';

/** The problems of a model's flags on a day (YYYY-MM-DD): a release flag with no remove-by, one that is not a day, or one already past. */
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

/** One line per flag with the days it has left, for the log. */
export function flagReport(model, today) {
  const days = (day) => Math.round((Date.parse(day) - Date.parse(today)) / 86_400_000);
  const endpoints = (flag) => (flag.endpoints ?? []).join(', ') || 'no endpoint';
  return (model.featureFlags ?? []).filter((flag) => !flag.removeBy || DAY.test(flag.removeBy))
    .map((flag) => (flag.removeBy
      ? `${flag.key}: remove by ${flag.removeBy}, ${days(flag.removeBy)} days left (${endpoints(flag)})`
      : `${flag.key}: ${flag.kind} flag, kept while its feature is (${endpoints(flag)})`));
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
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
