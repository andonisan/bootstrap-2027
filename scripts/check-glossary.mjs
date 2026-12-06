#!/usr/bin/env node
import { spawnSync } from 'node:child_process';
import { readFileSync } from 'node:fs';
import { dirname, join } from 'node:path';
import { fileURLToPath } from 'node:url';
import { glossaryTerms } from './model/glossary.mjs';

const SUFFIXES = ['ments', 'ment', 'ions', 'ion', 'ing', 'ed', 'es', 's', 'e'];
export const stem = (word) => {
  const lower = word.toLowerCase();
  const suffix = SUFFIXES.find((end) => lower.length - end.length >= 3 && lower.endsWith(end));
  return suffix ? lower.slice(0, -suffix.length) : lower;
};

export const words = (text) => text.replace(/([a-z0-9])([A-Z])/g, '$1 $2').replace(/([A-Z]+)([A-Z][a-z])/g, '$1 $2')
  .split(/[^A-Za-z0-9]+/).filter(Boolean).map(stem);

const contains = (haystack, needle) => haystack.some((_, i) => needle.every((word, j) => haystack[i + j] === word));

export function identifiers(source) {
  const code = source.replace(/\/\/.*$/gm, '').replace(/"(?:[^"\\]|\\.)*"/g, '""');
  return new Set([...code.matchAll(/\b[A-Z][A-Za-z0-9]*\b/g)].map((m) => m[0]));
}

export function domainTypes(source) {
  return [...source.matchAll(/^(?:public|internal)\s+(?:sealed\s+|abstract\s+|static\s+|readonly\s+|partial\s+)*(?:class|record|struct|interface|enum|union)\s+(?:struct\s+)?([A-Z]\w*)/gm)].map((m) => m[1]);
}

export function compare(terms, codeNames, domainTypes) {
  const code = [...codeNames].map(words);
  const termWords = terms.map((term) => ({ term, words: words(term) }));
  const missing = termWords.filter(({ words: w }) => !code.some((name) => contains(name, w))).map(({ term }) => term);
  const unexplained = domainTypes.filter((type) => !termWords.some(({ words: w }) => contains(words(type), w)));
  return { missing, unexplained: [...new Set(unexplained)].sort() };
}

const HELP = `Each module's GLOSSARY.md against its code. A term is found when the words of some type, member or
enum value of the module contain its words, in order (each word cut to its stem: "Assignment" and
"ItemAssigned" share "assign"). A top-level type of the module's Domain/ folder is explained when its name
contains the words of a term (ItemId and ItemAdded contain Item).

  node scripts/check-glossary.mjs          report both lists per module; exit 1 if any is not empty
  node scripts/check-glossary.mjs --report  print the same and exit 0`;

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  if (process.argv.includes('--help')) {
    console.log(HELP);
    process.exit(0);
  }
  const root = fileURLToPath(new URL('..', import.meta.url));
  const files = spawnSync('git', ['ls-files', '-co', '--exclude-standard', 'src/Modules'], { cwd: root, encoding: 'utf8' }).stdout.split('\n').filter(Boolean);
  let problems = 0;
  for (const glossary of files.filter((f) => /^src\/Modules\/[^/]+\/GLOSSARY\.md$/.test(f))) {
    const module = dirname(glossary);
    const sources = files.filter((f) => f.startsWith(`${module}/`) && f.endsWith('.cs') && !f.includes('/Migrations/'));
    const read = (f) => readFileSync(join(root, f), 'utf8');
    const names = new Set(sources.flatMap((f) => [...identifiers(read(f))]));
    const domain = sources.filter((f) => f.includes('/Domain/')).flatMap((f) => domainTypes(read(f)));
    const { missing, unexplained } = compare(glossaryTerms(read(glossary)), names, domain);
    problems += missing.length + unexplained.length;
    console.log(`${glossary}: ${glossaryTerms(read(glossary)).length} terms, ${domain.length} domain types`);
    for (const term of missing) console.log(`  term not in the code: ${term}`);
    for (const type of unexplained) console.log(`  domain type without its words in the glossary: ${type}`);
  }
  process.exit(problems && !process.argv.includes('--report') ? 1 : 0);
}
