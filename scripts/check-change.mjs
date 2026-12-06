#!/usr/bin/env node
import { readFileSync } from 'node:fs';
import { CHECKS, runChecks } from './change/checks.mjs';

const HELP = `What a change did to the tests, and whether it stayed where its plan said it would land.

  node scripts/check-change.mjs --base <ref> [--head <ref>] [--seam <file>] [--only <id,id>] [--json]

Checks: tests-touched (a test that stood at the base was changed outside the seam), tests-lost-or-skipped
(a test name is gone, or a skip was added) and out-of-seam (a path the seam does not cover). The seam is
one line per path, folder (everything under it) or glob (* and ? within a folder, ** across folders).
Exit 0 clear, 1 findings, 2 could not tell.`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

function options(argv) {
  const opts = { base: process.env.CHECK_BASE ?? null, head: 'HEAD', seam: null, only: CHECKS, json: false };
  for (let i = 0; i < argv.length; i += 1) {
    const flag = argv[i];
    if (flag === '--json') opts.json = true;
    else if (['--base', '--head', '--seam', '--only'].includes(flag) && argv[i + 1]) opts[flag.slice(2)] = argv[++i];
    else throw new Error(`unknown or incomplete option ${flag}`);
  }
  if (!opts.base) throw new Error('--base <ref> is required (or CHECK_BASE)');
  if (typeof opts.only === 'string') opts.only = opts.only.split(',');
  const unknown = opts.only.filter((id) => !CHECKS.includes(id));
  if (unknown.length) throw new Error(`no check ${unknown.join(', ')}; checks: ${CHECKS.join(', ')}`);
  return opts;
}

try {
  const opts = options(process.argv.slice(2));
  const seamText = opts.seam === null ? null : readFileSync(opts.seam, 'utf8');
  const report = runChecks({ cwd: process.cwd(), base: opts.base, head: opts.head, seamText, only: opts.only });
  if (opts.json) console.log(JSON.stringify(report));
  else {
    console.log(`${report.base.slice(0, 10)}..${report.head.slice(0, 10)}: ${report.files} files changed`);
    for (const [id, r] of Object.entries(report.results)) {
      console.log(`${r.status.toUpperCase().padEnd(14)} ${id}  (${r.why})`);
      for (const finding of r.findings) console.log(`  ${finding}`);
    }
  }
  const statuses = Object.values(report.results).map((r) => r.status);
  process.exit(statuses.includes('findings') ? 1 : statuses.includes('unknown') ? 2 : 0);
} catch (error) {
  console.error(`check-change: ${error.message}`);
  process.exit(2);
}
