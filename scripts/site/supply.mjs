import { matches } from '../check-licenses.mjs';

const licenseOf = (component) => [...new Set((component.licenses ?? [])
  .map((entry) => entry.expression ?? entry.license?.id ?? entry.license?.name).filter(Boolean))].sort().join(' AND ');

export const ecosystemOf = (purl) => (purl.startsWith('pkg:') ? purl.slice(4).split('/')[0] : '');

export function supplyChain({ sbom, summary = null, policy = { exceptions: [] } }) {
  const byPurl = new Map();
  for (const component of sbom.components ?? []) {
    if (!component.purl || byPurl.has(component.purl)) continue;
    const exception = policy.exceptions.find((e) => matches(e.packages, component.purl));
    const read = licenseOf(component);
    byPurl.set(component.purl, {
      name: component.name ?? component.purl,
      version: component.version ?? '',
      ecosystem: ecosystemOf(component.purl),
      license: read || exception?.license || '',
      fromPolicy: !read && Boolean(exception?.license),
      purl: component.purl,
    });
  }
  const packages = [...byPurl.values()].sort((a, b) => a.name.localeCompare(b.name) || a.version.localeCompare(b.version));
  const exceptions = policy.exceptions.map((e) => ({
    packages: e.packages, license: e.license, reason: e.reason, accept: e.accept === true,
    used: packages.filter((p) => matches(e.packages, p.purl)).length,
  }));
  return { packages, summary, exceptions, decision: policy.decision ?? null };
}
