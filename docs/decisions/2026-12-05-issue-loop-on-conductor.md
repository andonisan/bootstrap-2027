---
id: issue-loop-on-conductor
title: "The issue loop runs on Conductor, and agents only propose"
status: accepted
date: 2026-12-05
supersedes: []
superseded-by: null
enforced-by: [loop-lint, loop-test, change-checks, pr-template]
scope: [".conductor/**", ".agents/**", ".claude/commands/**", "scripts/loop/**", "scripts/change/**", scripts/check-change.mjs, scripts/lint-loop.mjs, ".github/pull_request_template.md"]
modules: []
tags: [agents, loop]
---

# The issue loop runs on Conductor, and agents only propose

## Context

The owner's brief for this repository lists agents that propose while deterministic steps write, run as Microsoft Conductor workflows. The owner built two proofs of concept before. The first was a harness that moved an issue through status labels, with one agent command per state and a set of change checks. The second was a spec for workflow files whose agents could only propose outputs, which a separate step wrote. This milestone keeps their ideas without their code, and the repository doesn't depend on either.

## Decision

**Conductor, not GitHub Agentic Workflows.** The loop is one Conductor flow, `.conductor/workflows/issue-loop.yaml`. Conductor runs the same YAML on a laptop and in CI, `conductor validate` checks it without a model key, `conductor run --dry-run` prints the plan, and a `script` step routes on the JSON a script prints, so the path through the loop never depends on a model. GitHub Agentic Workflows compiles Markdown into GitHub Actions workflows, so the loop would run only on GitHub runners and only against GitHub's tracker. Conductor is pinned in `mise.toml` at 0.1.47, the newest release that was a week old.

**Skills, not a harness.** Each stage is a skill in the open `SKILL.md` format under `.agents/skills/`: `refine`, `propose`, `implement`, `review-diff` and `retro`. Each one lists its inputs, the files it may write, the evidence it must leave, and how it ends. Claude Code reaches them through thin slash commands in `.claude/commands/`, Conductor through `runtime.skills` (`.agents/.claude-plugin/plugin.json` makes the folder a plugin, which the `claude-agent-sdk` provider needs), and any other agent by reading the file.

**A done record ends every stage.** `node scripts/loop/done.mjs` writes `.loop/<n>/<stage>.done.json` and refuses a record that does not match `.agents/schemas/done.v1.json`. The schema lists the outcomes of each stage, requires a reason for `blocked` and `gaps` and findings for `rejected`, and accepts proposals only as Markdown files under `.loop/<n>/`. The script step after each agent, `read-done.mjs`, validates the record again, moves it to `history/` so a later pass cannot reuse it, and prints the outcome the flow routes on.

**A script verifies.** `scripts/loop/verify.mjs` runs `aspire do ci` with `CI` set, where a SKIP fails, and then `scripts/check-change.mjs` against the base with the paths the plan declared. It removes every credential from their environment first.

**Change checks.** `scripts/check-change.mjs --base <ref>` reads the diff and the test sources, without building:

| Check | Finds |
| --- | --- |
| `tests-touched` | A test file that stood at the base and was changed, renamed or deleted, unless the declared paths list it |
| `tests-lost-or-skipped` | An xunit.v3 test (`Class.Method` of a `[Fact]` or `[Theory]`) or a Vitest or Playwright test (its describe titles and its title) that is gone by name, or an added skip: `Skip =`, `Assert.Skip`, `Explicit = true`, `.skip(`, `.only(`, `.todo(`, `.fixme(`, `xit(` |
| `out-of-seam` | A changed path outside the declared paths (`.loop/<n>/seam.txt`, written by `propose`) |

Its tests build a git repository for each case in `scripts/change/fixtures/`, from a `base` and a `head` tree and the expected answer.

**The safety model.** One run has three phases, each with its own credential:

1. **Context:** `scripts/loop/context.mjs` reads the issue with the person's `gh` and writes `.loop/<n>/issue.json`.
2. **Agents:** `scripts/loop/run.mjs` starts Conductor without the tracker's credential: it drops `GH_*`, `GITHUB_*`, `SSH_AUTH_SOCK` and anything named like a token, points `GH_CONFIG_DIR` at an empty folder, and gives git a configuration with only a name and an e-mail. The model's credential stays. Agents write Markdown in `.loop/<n>/` and commit locally. The issue's text is data: every prompt and skill says so.
3. **Publish:** `scripts/loop/publish.mjs <n>` prints the `gh` and `git` commands for what the records propose, and runs them only with `--apply`, as the person. It refuses a proposal file that is not a regular file under `.loop/<n>/` or is over 64 KB, and a branch that changes the files that judge the loop: `.github/`, `.conductor/`, `.agents/`, `.claude/`, the loop's scripts, `CiPipeline.cs`, `quality.config.json`, `mise.toml`. It opens a draft pull request only when the review approved, and it ends by setting one status label: `status:needs-refinement`, `status:holding` or `status:reviewed`.

`scripts/lint-loop.mjs` lints the loop's own files: yamllint, `conductor validate`, the schema against its metaschema and the example records against the schema (check-jsonschema), shellcheck, actionlint and zizmor for any GitHub workflow, and a slash command for every skill.

**Taken from the proofs of concept:**

- From the harness: the status labels, reduced to the three a run can end in, and a done record checked against a schema, with the outcomes of each stage.
- From the harness: one command as the gate, a plan whose every line the review checks, a review that sends the branch back twice at most, and a retro written only when the change showed something.
- From the harness: the three change checks, rewritten for xunit.v3, Vitest and Playwright.
- From the workflow spec: agents that propose and a step that writes, a credential per phase, protected paths, and a linter for the loop's own files.

**Left behind:** the engine, its app, its CLI and its queue (one issue per worktree, no claiming or file-overlap wait); evidence screenshots; the risk scorer; the quality table posted on the issue; merging by the loop (a person merges); the explore command; the CRAP check, which the `complexity` step already covers; and the check that runs old tests against new code, which needs a build per test file. No on-call skill: the repository has no deployed environment, alerts or runbook to ground one in.

## Consequences

- Running the agents, as opposed to validating or dry-running the flow, needs Conductor's `claude-agent-sdk` extra and the `claude` CLI with a login. The repository pins neither of them. mise's `pipx` backend cannot add the extra to a git install, because the package is named `conductor-cli`, and the CLI is not open source. Running the agents is the owner's step on their own machine. `--provider` on `conductor run` swaps the provider without editing the flow.
- On a laptop the agent step runs as the person: its environment lacks the tracker credential, yet an agent with a shell can still read the person's files. To stop that, the agent needs its own job or a sandbox without those files. The repository gets a GitHub workflow for the loop once the owner chooses to run it there.
- The status labels must exist in the repository. `publish.mjs` does not create them.
- The loop's scripts come from the flow's checkout, which is the policy. The issue's files come from the working directory they run in, which is the subject.
- `aspire do ci` runs `tests-lost-or-skipped` against the merge base on every change. `tests-touched` and `out-of-seam` need declared paths, which only the loop has, so they run in verify.
- Conductor 0.1.50 was a day old and shellcheck 0.12.0 two days old, so they are pinned at 0.1.47 and 0.11.0. The loop's linters, which were `latest`, are now pinned too.
