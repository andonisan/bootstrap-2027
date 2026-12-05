---
id: scanners-cli-or-container
title: "Security scanners: Semgrep, gitleaks and Trivy, CLI or container"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [semgrep, gitleaks, trivy, api-build]
scope: [scripts/verify.mjs, pnpm-workspace.yaml, mise.toml, Directory.Packages.props]
modules: []
tags: [security]
---

# Security scanners: Semgrep, gitleaks and Trivy, CLI or container

## Context

The scanners have to run on a laptop and in CI with the same result, with or without the tools installed. The earlier app used TruffleHog for secrets, run only in a container.

## Decision

- Semgrep (community rules for C#, TypeScript and React), gitleaks (`dir` mode, over the working tree) and Trivy (vulnerabilities, misconfiguration and secrets, HIGH and CRITICAL) each run as a step. gitleaks replaces TruffleHog: `mise` installs it as one binary, and it does not call the network to verify a finding.
- Each step runs the CLI when it is on the path (`mise install` puts it there), else the pinned image with Docker or Podman, else prints SKIP with the reason. They scan a copy of the files git tracks or would track, so `node_modules`, `bin` and `obj` are never scanned.
- NuGet vulnerabilities are caught by the build (`NuGetAudit`, warnings as errors). Trivy covers `pnpm-lock.yaml` and `Directory.Packages.props`.
- `pnpm-workspace.yaml` sets the supply-chain settings Semgrep asks for. A release is installed only after a week (`minimumReleaseAge`), never one that dropped its provenance (`trustPolicy: no-downgrade`), and never a git or tarball subdependency (`blockExoticSubdeps`).

## Consequences

- With `minimumReleaseAge`, a dependency newer than a week cannot be added until it is a week old. The frozen lockfile install is not affected.
- The CLI that `mise` installs is `latest`. The images are pinned in `scripts/verify.mjs`. A difference between them shows up as a different finding.
