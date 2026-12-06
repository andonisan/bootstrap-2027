#!/usr/bin/env node
// The licence of every component of a CycloneDX SBOM against license-policy.json. A component passes when its
// licence expression is made of allowed licences, or when an exception names it, with its reason. An unknown
// licence fails, and so does an exception that matches no component or contradicts what the SBOM says. A package the
// policy denies fails whatever its licence, with the policy's reason.
//
//   node scripts/check-licenses.mjs <sbom.cdx.json> [--summary <file>]   exit 1 on a finding
import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';

const ROOT = fileURLToPath(new URL('..', import.meta.url));

/** The licences of each distinct package (by purl) of a CycloneDX SBOM, joined with AND when it lists several. */
export function components(sbom) {
  const byPurl = new Map();
  for (const component of sbom.components ?? []) {
    if (!component.purl) continue;
    const licenses = byPurl.get(component.purl) ?? new Set();
    for (const entry of component.licenses ?? []) {
      const name = entry.expression ?? entry.license?.id ?? entry.license?.name;
      if (name) licenses.add(name);
    }
    byPurl.set(component.purl, licenses);
  }
  return [...byPurl].map(([purl, licenses]) => ({ purl, license: [...licenses].sort().join(' AND ') || null }));
}

/** Whether a purl matches a pattern in which `*` stands for any run of characters. */
export function matches(pattern, purl) {
  const [first, ...rest] = pattern.split('*');
  if (!purl.startsWith(first)) return false;
  let at = first.length;
  for (const [i, part] of rest.entries()) {
    if (i === rest.length - 1) return purl.length - part.length >= at && purl.endsWith(part);
    const found = purl.indexOf(part, at);
    if (found < 0) return false;
    at = found + part.length;
  }
  return at === purl.length;
}

/** Whether an SPDX expression holds with these licences: one side of an OR, every side of an AND. */
export function satisfies(expression, allowed) {
  const plain = expression.replace(/[()]/g, ' ');
  return plain.split(/\s+OR\s+/).some((alternative) => alternative.split(/\s+AND\s+/).every((id) => allowed.has(id.trim())));
}

export function check(sbom, policy) {
  const allowed = new Set(policy.allowed);
  const exceptions = policy.exceptions.map((exception) => ({ ...exception, used: 0 }));
  const findings = [];
  const counts = {};
  const excepted = [];
  for (const exception of exceptions)
    if (!exception.reason?.trim()) findings.push(`exception ${exception.packages} has no reason`);
  const denied = policy.denied ?? [];
  for (const entry of denied) if (!entry.reason?.trim()) findings.push(`denied ${entry.packages} has no reason`);
  const all = components(sbom);
  for (const { purl, license: read } of all) {
    const deniedBy = denied.find((entry) => matches(entry.packages, purl));
    if (deniedBy) {
      findings.push(`${purl}: denied by the policy: ${deniedBy.reason}`);
      continue;
    }
    const exception = exceptions.find((e) => matches(e.packages, purl));
    if (exception) exception.used += 1;
    if (exception && read && read !== exception.license) {
      findings.push(`${purl}: the SBOM says ${read}, its exception says ${exception.license}`);
      continue;
    }
    const license = read ?? exception?.license ?? null;
    counts[license ?? 'unknown'] = (counts[license ?? 'unknown'] ?? 0) + 1;
    if (!license) findings.push(`${purl}: unknown licence`);
    else if (satisfies(license, allowed)) continue;
    else if (exception?.accept) excepted.push(`${purl}: ${license}`);
    else findings.push(`${purl}: ${license} is not allowed`);
  }
  for (const exception of exceptions.filter((e) => !e.used)) findings.push(`exception ${exception.packages} matches no component`);
  return { components: all.length, licenses: counts, accepted: excepted, findings };
}

if (process.argv[1] === fileURLToPath(import.meta.url)) {
  const [file, flag, summaryFile] = process.argv.slice(2);
  if (!file || (flag && flag !== '--summary')) {
    console.error('usage: node scripts/check-licenses.mjs <sbom.cdx.json> [--summary <file>]');
    process.exit(2);
  }
  const policy = JSON.parse(readFileSync(`${ROOT}/license-policy.json`, 'utf8'));
  const result = check(JSON.parse(readFileSync(file, 'utf8')), policy);
  if (summaryFile) writeFileSync(summaryFile, `${JSON.stringify(result, null, 2)}\n`);
  const top = Object.entries(result.licenses).sort((a, b) => b[1] - a[1]).map(([name, n]) => `${n} ${name}`).join(', ');
  console.log(`${result.components} components: ${top}`);
  for (const line of result.accepted) console.log(`  accepted by an exception: ${line}`);
  for (const line of result.findings) console.error(`  ${line}`);
  console.log(result.findings.length ? `${result.findings.length} licence findings` : 'every licence is allowed or excepted');
  process.exit(result.findings.length ? 1 : 0);
}
