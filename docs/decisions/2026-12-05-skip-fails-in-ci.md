# A SKIP is a failure in CI

- **Status:** Accepted
- **Date:** 2026-12-05

## Context

A step that cannot run prints SKIP with its reason, such as a missing container runtime or a missing `aspire` CLI. On a laptop that is the right answer, because the person sees the reason and the rest of the checks still run. In CI it would let a merge through with a check that never ran, and a green run would hide it.

## Decision

`scripts/verify.mjs` turns a SKIP into a FAIL when the `CI` environment variable is set, with the reason in the note ("SKIP is a failure in CI: no container runtime …"). Locally, without `CI`, a SKIP stays a SKIP. GitHub Actions and most CI services set `CI` on their own.

## Consequences

- A CI runner has to provide every tool the steps use: `mise install`, a container runtime for SQL Server and the scanners, and the `aspire` CLI for the end-to-end tests.
- To see on a laptop what CI would say, run `CI=1 aspire do ci`.
