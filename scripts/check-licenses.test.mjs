import assert from 'node:assert/strict';
import { test } from 'node:test';
import { check, components, matches, satisfies } from './check-licenses.mjs';

const component = (purl, ...licenses) => ({ purl, licenses: licenses.map((id) => (id.includes(' ') ? { expression: id } : { license: { id } })) });
const sbom = (...list) => ({ components: list });
const policy = (exceptions = []) => ({ allowed: ['MIT', 'Apache-2.0', 'MPL-2.0'], exceptions });

test('a package listed twice is one component, with every licence it was given', () => {
  const list = components(sbom(component('pkg:npm/a@1', 'MIT'), component('pkg:npm/a@1', 'Apache-2.0'), { name: 'pnpm-lock.yaml' }));
  assert.deepEqual(list, [{ purl: 'pkg:npm/a@1', license: 'Apache-2.0 AND MIT' }]);
});

test('a * in an exception stands for any run of characters, and nothing else is special', () => {
  assert.ok(matches('pkg:npm/%40rolldown/binding-*', 'pkg:npm/%40rolldown/binding-linux-x64-gnu@1.3.4'));
  assert.ok(matches('pkg:nuget/Fractions@*', 'pkg:nuget/Fractions@7.3.0'));
  assert.ok(matches('pkg:nuget/Platforms@1.1.0', 'pkg:nuget/Platforms@1.1.0'));
  assert.ok(matches('pkg:npm/a*b*c', 'pkg:npm/aXbYc'));
  assert.ok(!matches('pkg:nuget/Platforms@1.1.0', 'pkg:nuget/Platforms@1.1.01'));
  assert.ok(!matches('pkg:npm/jscpd-*', 'pkg:npm/jscpd@5.4.3'));
  assert.ok(!matches('pkg:npm/a.b@*', 'pkg:npm/aXb@1'));
  assert.ok(!matches('pkg:npm/ab*b', 'pkg:npm/ab'));
});

test('an OR needs one allowed side and an AND needs all of them', () => {
  const allowed = new Set(['MIT', 'Apache-2.0']);
  assert.ok(satisfies('MIT OR GPL-3.0-only', allowed));
  assert.ok(satisfies('(MIT AND Apache-2.0)', allowed));
  assert.ok(!satisfies('MIT AND GPL-3.0-only', allowed));
  assert.ok(!satisfies('LGPL-2.1-only', allowed));
});

test('copyleft and unknown licences fail, permissive ones pass', () => {
  const result = check(sbom(component('pkg:npm/ok@1', 'MIT'), component('pkg:npm/gpl@1', 'GPL-3.0-only'), component('pkg:nuget/Nameless@1')), policy());
  assert.deepEqual(result.findings, ['pkg:npm/gpl@1: GPL-3.0-only is not allowed', 'pkg:nuget/Nameless@1: unknown licence']);
  assert.deepEqual(result.licenses, { MIT: 1, 'GPL-3.0-only': 1, unknown: 1 });
});

test('an exception gives a licence the SBOM lacks, and accepts one outside the list only when it says so', () => {
  const exceptions = [
    { packages: 'pkg:npm/bin-*', license: 'MIT', reason: 'one platform of bin' },
    { packages: 'pkg:nuget/Vendor@*', license: 'LicenseRef-Vendor', accept: true, reason: 'build time only' },
    { packages: 'pkg:nuget/Other@*', license: 'LicenseRef-Other', reason: 'not accepted' },
  ];
  const result = check(sbom(component('pkg:npm/bin-linux@1'), component('pkg:npm/bin-darwin@1', 'MIT'),
    component('pkg:nuget/Vendor@2'), component('pkg:nuget/Other@3')), policy(exceptions));
  assert.deepEqual(result.accepted, ['pkg:nuget/Vendor@2: LicenseRef-Vendor']);
  assert.deepEqual(result.findings, ['pkg:nuget/Other@3: LicenseRef-Other is not allowed']);
});

test('an exception without a reason, unused or contradicted by the SBOM is a finding', () => {
  const exceptions = [
    { packages: 'pkg:npm/a@*', license: 'Apache-2.0', reason: 'says Apache' },
    { packages: 'pkg:npm/gone@*', license: 'MIT', reason: 'no longer a dependency' },
    { packages: 'pkg:npm/b@*', license: 'MIT', reason: ' ' },
  ];
  const result = check(sbom(component('pkg:npm/a@1', 'MIT'), component('pkg:npm/b@1')), policy(exceptions));
  assert.deepEqual(result.findings, [
    'exception pkg:npm/b@* has no reason',
    'pkg:npm/a@1: the SBOM says MIT, its exception says Apache-2.0',
    'exception pkg:npm/gone@* matches no component',
  ]);
});

test('the policy file allows no copyleft beyond MPL-2.0, and every exception has its reason', async () => {
  const { readFileSync } = await import('node:fs');
  const file = JSON.parse(readFileSync(new URL('../license-policy.json', import.meta.url), 'utf8'));
  assert.ok(!file.allowed.some((id) => /GPL|SSPL|EUPL|CDDL|EPL|OSL/i.test(id)), file.allowed.join(', '));
  for (const exception of file.exceptions) assert.ok(exception.reason.length > 20, exception.packages);
});

test('a denied package fails whatever its licence, and a denial needs a reason', () => {
  const denying = { ...policy(), denied: [{ packages: 'pkg:nuget/Ardalis.*', reason: 'commercial licence' }, { packages: 'pkg:nuget/Other@*', reason: ' ' }] };
  const result = check(sbom(component('pkg:nuget/Ardalis.GuardClauses@5.0.0', 'MIT'), component('pkg:npm/ok@1', 'MIT')), denying);
  assert.deepEqual(result.findings, [
    'denied pkg:nuget/Other@* has no reason',
    'pkg:nuget/Ardalis.GuardClauses@5.0.0: denied by the policy: commercial licence',
  ]);
});

