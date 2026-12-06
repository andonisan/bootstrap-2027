#!/usr/bin/env node
import { readFileSync } from 'node:fs';

export const CC_MAX = 10;
export const CC_TARGET = 7;
export const CRAP_MAX = 30;

export const crap = (cc, coverage) => cc ** 2 * (1 - coverage) ** 3 + cc;

export function methods(xml) {
  const found = [];
  for (const cls of xml.matchAll(/<class\s[^>]*name="([^"]+)"[^>]*filename="([^"]+)"[^>]*>([\s\S]*?)<\/class>/g)) {
    for (const m of cls[3].matchAll(/<method\s([^>]*)>/g)) {
      const attr = Object.fromEntries([...m[1].matchAll(/([\w-]+)="([^"]*)"/g)].map((a) => [a[1], a[2]]));
      const cc = Number(attr.complexity);
      const coverage = Number(attr['line-rate']);
      found.push({ method: `${cls[1]}.${attr.name}`, file: cls[2], cc, coverage, crap: crap(cc, coverage) });
    }
  }
  return found;
}

const HELP = `Complexity gate for the API, from the merged Cobertura report: every method has a cyclomatic
complexity of at most ${CC_MAX} and a CRAP score of at most ${CRAP_MAX}. CRAP = CC^2 * (1 - coverage)^3 + CC,
so a complex method passes only if its tests cover it.

  node scripts/check-complexity.mjs <merged Cobertura.xml>`;

if (import.meta.filename === process.argv[1]) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  const file = process.argv[2];
  if (!file) {
    console.error('usage: node scripts/check-complexity.mjs <Cobertura.xml>');
    process.exit(2);
  }
  const all = methods(readFileSync(file, 'utf8'));
  const violations = all.filter((m) => m.cc > CC_MAX || m.crap > CRAP_MAX).sort((a, b) => b.crap - a.crap);
  console.log(`${all.length} methods, ${violations.length} above CC ${CC_MAX} or CRAP ${CRAP_MAX}`);
  for (const v of violations)
    console.error(`FAIL ${v.method} (${v.file}): CC ${v.cc}, coverage ${(v.coverage * 100).toFixed(0)}%, CRAP ${v.crap.toFixed(1)}. Simplify it or test it.`);
  if (all.length === 0) console.error(`FAIL no methods in ${file}`);
  process.exit(violations.length || all.length === 0 ? 1 : 0);
}
