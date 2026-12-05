---
id: start-from-scratch
title: "Start from scratch with the practices of an earlier bootstrap"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: []
unenforced-reason: "The owner's brief says where the repository came from and what it keeps. Each practice it lists has a decision of its own, and those name their steps."
scope: [AGENTS.md, ARCHITECTURE.md]
modules: []
tags: [history]
---

# Start from scratch with the practices of an earlier bootstrap

## Context

An earlier bootstrap was built on a company template and platform: a Copier template, a workflows package, a UI package and an agent harness. Taking each of those out one by one worked. It also left comments, history and tooling that still assumed the platform.

## Decision

Start a new repository with an empty history and bring over only the practices that held up in use, one piece at a time, each with its check:

- Aspire as the one way to run (`aspire start`) and to check (`aspire do ci`, every step in parallel).
- Warnings as errors and curated analyzers (Meziantou, Roslynator and a generated subset of Sonar rules with thresholds), from the first commit.
- Architecture tests, coverage floors, a complexity gate, a duplication gate and a comment budget on diffs.
- Functional tests that share one SQL Server container, with one database per test project, running in parallel.
- Design tokens with measured contrast, in light and dark.
- Agents that propose while deterministic steps write, run as Microsoft Conductor workflows.

Left behind: the template, the workflows package and its 34 generated workflows, the UI package, the agent harness and most of its 60 skills, and the expense-claims domain.

## Consequences

- The domain is new and small: task lists that notify through an outbox. It grows in tagged milestones.
- The earlier bootstrap is frozen and archived. This repository takes no changes from it.
