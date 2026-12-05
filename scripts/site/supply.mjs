// What the supply chain view shows, from the CycloneDX SBOM, the licence summary of scripts/check-licenses.mjs
// and license-policy.json. Pure: scripts/site.mjs reads the files.
import { matches } from '../check-licenses.mjs';

const licenseOf = (component) => [...new Set((component.licenses ?? [])
  .map((entry) => entry.expression ?? entry.license?.id ?? entry.license?.name).filter(Boolean))].sort().join(' AND ');

/** `pkg:npm/%40scope/name@1.0.0` is of the `npm` ecosystem. */
export const ecosystemOf = (purl) => (purl.startsWith('pkg:') ? purl.slice(4).split('/')[0] : '');

/**
 * One row per distinct package (by purl), its licence read from the SBOM or, when the SBOM has none, from the
 * exception of the policy that names it (`fromPolicy`). The exceptions carry how many packages each one matches.
 */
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
