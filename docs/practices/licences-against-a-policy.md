---
id: licences-against-a-policy
title: "Each licence is checked against a policy"
decisions: [sbom-and-license-policy]
rules: []
steps: [sbom, loop-test]
---

# Each licence is checked against a policy

## Essence

The build writes a list of the packages the repository is made of (an SBOM) and checks each licence against an allow-list. Each exception gives its package and the reason.

## The problem it solves here

The `trivy` step looked for vulnerabilities, and no file listed what the repository was made of, or under which licences. A copyleft licence in a dependency can oblige the app to be published under it. A package can change its licence in an update: Ardalis.GuardClauses, Specification and SmartEnum moved to a commercial licence, and the policy denies them by name.

## Sketch

```json
{ "packages": "pkg:nuget/SonarAnalyzer.CSharp@*", "license": "LicenseRef-SonarSource-Source-Available-1.0", "accept": true, "reason": "A build-time analyzer ..." }
```

The policy is [`license-policy.json`](../../license-policy.json), and the check is [`check-licenses.mjs`](../../scripts/check-licenses.mjs).

## The cost

A licence change in an update fails the build until the policy says why it is fine. Packages whose metadata Trivy cannot read need an exception with the licence a person read.

## The signal that it is missing

Nobody can answer "are we affected?" when an advisory comes out. A GPL package found by a customer's lawyer.

## When not to apply it

For a throwaway prototype that nobody will run outside a laptop, the SBOM is enough without a policy.

## What enforces it

- `sbom` writes the CycloneDX SBOM with Trivy and fails on a licence outside the list, an exception without a reason, or one that matches no package.
- `loop-test` runs the tests of `check-licenses.mjs`.

## Where it comes from

Gérald Barré, ["Generating SBOM for NuGet packages"](https://www.meziantou.net/generating-sbom-for-nuget-packages.htm). Steve Smith, ["Some Ardalis packages going commercial"](https://ardalis.com/some-ardalis-packages-going-commercial/).

## Decision

[A CycloneDX SBOM from Trivy, and every licence checked against a policy](../decisions/2026-12-05-sbom-and-license-policy.md).
