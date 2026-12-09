#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { join } from 'node:path';
import { rawColours } from './contrast/raw-colours.mjs';

const HELP = `Measures the contrast of the colour pairs listed in DESIGN.md's "Contrast" table, in light and dark,
from the tokens in apps/web/src/app/styles/tokens.css. Fails if a pair is under its minimum or if the
ratio written in DESIGN.md is not the measured one. Fails too if a file under apps/web/src other than
tokens.css writes a colour by hand: a hex value, a colour function or a utility of the Tailwind palette.

  node scripts/check-contrast.mjs`;
if (process.argv.includes('--help')) {
  console.log(HELP);
  process.exit(0);
}

const ROOT = join(import.meta.dirname, '..');
const css = readFileSync(join(ROOT, 'apps/web/src/app/styles/tokens.css'), 'utf8');
const design = readFileSync(join(ROOT, 'DESIGN.md'), 'utf8');

const primitives = Object.fromEntries([...css.matchAll(/--([\w-]+):\s*(#[0-9a-f]{6});/gi)].map((m) => [m[1], m[2]]));
const semantic = Object.fromEntries(
  [...css.matchAll(/--([\w-]+):\s*light-dark\(var\(--([\w-]+)\),\s*var\(--([\w-]+)\)\);/g)].map((m) => [
    m[1],
    { light: primitives[m[2]], dark: primitives[m[3]] },
  ]),
);

function luminance(hex) {
  const channel = (i) => {
    const c = Number.parseInt(hex.slice(i, i + 2), 16) / 255;
    return c <= 0.04045 ? c / 12.92 : ((c + 0.055) / 1.055) ** 2.4;
  };
  return 0.2126 * channel(1) + 0.7152 * channel(3) + 0.0722 * channel(5);
}

export function contrast(a, b) {
  const [hi, lo] = [luminance(a), luminance(b)].sort((x, y) => y - x);
  return (hi + 0.05) / (lo + 0.05);
}

const section = design.split(/^## Contrast$/m)[1]?.split(/^## /m)[0] ?? '';
const rows = [...section.matchAll(/^\|\s*`([\w-]+)`\s*\|\s*`([\w-]+)`\s*\|\s*([\d.]+)\s*\|\s*([\d.]+)\s*\|\s*([\d.]+)\s*\|$/gm)];
const failures = [];
if (rows.length === 0) failures.push('DESIGN.md has no rows in its "Contrast" table');

for (const [, fg, bg, min, ...written] of rows) {
  if (!semantic[fg] || !semantic[bg]) {
    failures.push(`${fg} on ${bg}: not a light-dark() token in tokens.css`);
    continue;
  }
  ['light', 'dark'].forEach((mode, i) => {
    const ratio = Math.floor(contrast(semantic[fg][mode], semantic[bg][mode]) * 10) / 10;
    const label = `${fg} on ${bg} (${mode})`;
    if (ratio < Number(min)) failures.push(`${label}: ${ratio} is under ${min}`);
    else if (ratio !== Number(written[i])) failures.push(`${label}: DESIGN.md says ${written[i]}, measured ${ratio}`);
    else console.log(`ok ${label}: ${ratio} (minimum ${min})`);
  });
}

const TOKENS = 'apps/web/src/app/styles/tokens.css';
const sources = spawnSync('git', ['ls-files', '--', 'apps/web/src/**/*.ts', 'apps/web/src/**/*.tsx', 'apps/web/src/**/*.css'], { cwd: ROOT, encoding: 'utf8' }).stdout.split('\n').filter((file) => file && file !== TOKENS);
for (const file of sources)
  for (const { line, colour } of rawColours(readFileSync(join(ROOT, file), 'utf8'))) failures.push(`${file}:${line}: ${colour} is a colour written by hand; use a token of tokens.css`);

for (const failure of failures) console.error(`FAIL ${failure}`);
process.exit(failures.length ? 1 : 0);
