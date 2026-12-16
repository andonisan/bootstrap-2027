#!/usr/bin/env node
import { readFileSync } from 'node:fs';
import { join } from 'node:path';

const HELP = `The pull request template keeps its three sections and the lines each one asks for.

  node scripts/check-pr-template.mjs`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

const text = readFileSync(join(import.meta.dirname, '..', '.github/pull_request_template.md'), 'utf8');
const required = ['## Summary', '## Evidence', 'Not run:', '## Merge Danger', '**Door:**', 'one-way', 'two-way', '**Blast radius:**', '**Why:**', 'verification report'];
const missing = required.filter((piece) => !text.includes(piece));
for (const piece of missing) console.error(`FAIL .github/pull_request_template.md lacks "${piece}"`);
if (!missing.length) console.log('the pull request template has Summary, Evidence (with Not run and the verification report) and Merge Danger');
process.exit(missing.length ? 1 : 0);
