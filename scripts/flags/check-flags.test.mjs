import assert from 'node:assert/strict';
import { spawnSync } from 'node:child_process';
import { mkdtempSync, readFileSync, writeFileSync } from 'node:fs';
import { tmpdir } from 'node:os';
import { join } from 'node:path';
import { test } from 'node:test';
import { fileURLToPath } from 'node:url';
import { flagProblems, flagReport } from '../check-flags.mjs';

const flag = (removeBy) => ({ key: 'due-dates', owner: 'Todos', at: 'TodosFlags.cs:9', removeBy, endpoints: ['PUT /due-date'] });

test('a flag before or on its remove-by day passes', () => {
  assert.deepEqual(flagProblems({ featureFlags: [flag('2027-03-31')] }, '2027-03-31'), []);
  assert.deepEqual(flagProblems({ featureFlags: [] }, '2027-03-31'), []);
});

test('a flag the day after its remove-by day fails, with its owner and place', () => {
  const [problem] = flagProblems({ featureFlags: [flag('2027-03-31')] }, '2027-04-01');
  assert.match(problem, /due-dates \(TodosFlags\.cs:9, owner Todos\) was to be removed by 2027-03-31/);
});

test('a flag without a remove-by day, or with one that is not a day, fails', () => {
  assert.match(flagProblems({ featureFlags: [flag(undefined)] }, '2027-01-01')[0], /has no remove-by day/);
  assert.match(flagProblems({ featureFlags: [flag('next spring')] }, '2027-01-01')[0], /not a day/);
});

test('a model without flags fails: it predates them', () => {
  assert.match(flagProblems({}, '2027-01-01')[0], /no featureFlags/);
});

test('the report says how many days each flag has left', () => {
  assert.deepEqual(flagReport({ featureFlags: [flag('2027-03-31')] }, '2027-03-01'), ['due-dates: remove by 2027-03-31, 30 days left (PUT /due-date)']);
});

test('the script exits 1 on a flag past its day and 0 otherwise', () => {
  const dir = mkdtempSync(join(tmpdir(), 'check-flags-'));
  const model = join(dir, 'model.json');
  writeFileSync(model, JSON.stringify({ featureFlags: [flag('2027-03-31')] }));
  const script = fileURLToPath(new URL('../check-flags.mjs', import.meta.url));
  const run = (today) => spawnSync(process.execPath, [script, '--model', model, '--today', today], { encoding: 'utf8' });
  assert.equal(run('2027-03-31').status, 0);
  const late = run('2027-04-01');
  assert.equal(late.status, 1);
  assert.match(late.stderr, /FAIL due-dates/);
});

test('every flag of the committed model has an owner, a description and a remove-by day', () => {
  const model = JSON.parse(readFileSync(new URL('../../docs/model/model.json', import.meta.url), 'utf8'));
  assert.ok(model.featureFlags.length > 0);
  assert.ok(model.featureFlags.every((each) => each.removeBy && each.owner && each.description));
});

test('the web knows exactly the flags of the catalog', () => {
  const model = JSON.parse(readFileSync(new URL('../../docs/model/model.json', import.meta.url), 'utf8'));
  const source = readFileSync(new URL('../../apps/web/src/shared/api/features.ts', import.meta.url), 'utf8');
  const web = /export const FLAGS = \[([^\]]*)\] as const;/.exec(source)?.[1].match(/'[^']+'/g)?.map((key) => key.slice(1, -1)) ?? [];
  assert.deepEqual(web.sort(), model.featureFlags.map((flag) => flag.key).sort());
});
