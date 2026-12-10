#!/usr/bin/env node
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { committedVersions } from './change/base.mjs';

const HELP = `Coverage floors, per .NET assembly and for the web, from quality.config.json. A floor is only raised:
this fails if any floor is lower than in HEAD or in the base of the change (BASE_REF, else the merge
base with origin/main), or if a floor of either is gone.

  node scripts/check-coverage.mjs --api <merged Cobertura.xml>
  node scripts/check-coverage.mjs --web <cobertura-coverage.xml>`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

const ROOT = join(import.meta.dirname, '..');
const CONFIG = 'quality.config.json';
const pct = (rate) => `${(rate * 100).toFixed(2)}%`;

const current = JSON.parse(readFileSync(join(ROOT, CONFIG), 'utf8')).coverage;
const committed = committedVersions(ROOT, CONFIG).map(({ where, text }) => ({ where, coverage: JSON.parse(text).coverage }));

function loosened() {
  const floors = (coverage) => ({ web: coverage.web, ...Object.fromEntries(Object.entries(coverage.api).map(([k, v]) => [`api ${k}`, v])) });
  const now = floors(current);
  return committed.flatMap(({ where, coverage }) => Object.entries(floors(coverage))
    .filter(([name, floor]) => !(now[name] >= floor))
    .map(([name, floor]) => `${name}: ${now[name] === undefined ? 'removed' : pct(now[name])} < ${pct(floor)} in ${where}`));
}

function packageRates(xml) {
  const rates = {};
  for (const m of xml.matchAll(/<package\s+name="([^"]+)"\s+line-rate="([\d.]+)"/g)) rates[m[1]] = Number(m[2]);
  return rates;
}

function rootRate(xml) {
  const m = xml.match(/<coverage[^>]*\sline-rate="([\d.]+)"/);
  return m ? Number(m[1]) : Number.NaN;
}

const [mode, file] = process.argv.slice(2);
if (!['--api', '--web'].includes(mode) || !file) {
  console.error('usage: node scripts/check-coverage.mjs --api|--web <cobertura.xml>');
  process.exit(2);
}

const failures = loosened().map((line) => `floor loosened: ${line}`);
const xml = readFileSync(file, 'utf8');
const measured = mode === '--web' ? { web: rootRate(xml) } : packageRates(xml);
const floors = mode === '--web' ? { web: current.web } : current.api;

for (const [name, floor] of Object.entries(floors)) {
  const rate = measured[name];
  if (rate === undefined || Number.isNaN(rate)) failures.push(`${name}: no coverage data in ${file}`);
  else if (rate < floor) failures.push(`${name}: ${pct(rate)} < floor ${pct(floor)}`);
  else console.log(`ok ${name}: ${pct(rate)} (floor ${pct(floor)})`);
}
if (mode === '--api')
  for (const name of Object.keys(measured).filter((n) => !(n in floors)))
    failures.push(`${name}: measured but has no floor in ${CONFIG}`);

for (const failure of failures) console.error(`FAIL ${failure}`);
process.exit(failures.length ? 1 : 0);
