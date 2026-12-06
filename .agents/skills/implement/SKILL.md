---
name: implement
description: |
  Build an issue's plan on its branch with tests, commit locally, and write the pull request body. Use for "build issue 42" or the third step of the issue loop.
---

# Build the plan

Build the plan of issue `<n>` on the branch you are on. The job ends when the code and its tests are committed and the pull request body is written. The shared rules are in [`.agents/README.md`](../../README.md).

## Inputs

- `.loop/<n>/plan.md`: what to build. A missing plan ends the run as `blocked`, since `propose` did not finish.
- `.loop/<n>/seam.txt`: the paths the change may touch.
- On a second pass, the review's findings. Inside the loop they come in the prompt. By hand, read `.loop/<n>/review.md`. Answer each one in the code.
- `AGENTS.md` for the rules. Every addition comes with the check that fails when it breaks.

## What it may write

1. The code and the tests the plan names, inside the paths of `seam.txt`. A file outside them goes in `--problem`, or ends the run as `blocked` when the plan cannot be done without it. It never goes into the diff unmentioned.
2. Local commits, in Spanish, each with a short subject that says the result. Keep every commit and leave the branch unpushed: publishing pushes it after the run.
3. `.loop/<n>/pull-request.md`: the pull request body, with the sections of `.github/pull_request_template.md`. The summary comes from the plan. Evidence lists what you ran with its result, and **Not run** lists at least `aspire do ci`, which verify runs next. Merge Danger comes from the plan.

Tests keep their assertions and run: deleting, skipping or weakening one to get a green run is a finding against you. Changes to `.github/`, `.conductor/`, `.agents/`, `scripts/loop/`, `mise.toml` or a threshold in `quality.config.json` belong to a person, and publishing refuses a branch that has them.

## Evidence

Build and test what you changed, and record each command:

- `dotnet build Bootstrap.slnx -c Release` and the tests you touched through their step, which starts the SQL Server they run against: `node scripts/verify.mjs --step test-unit`, `--step test-functional` or `--step specs`. A new use case follows the [`add-a-slice`](../add-a-slice/SKILL.md) skill.
- For the web, `pnpm --filter @bootstrap/web exec vitest run` and `pnpm --filter @bootstrap/web exec tsc --noEmit -p tsconfig.json`.
- `node scripts/check-change.mjs --base <base> --seam .loop/<n>/seam.txt`, which verify runs again.

Leave `aspire do ci` to verify, which runs it right after this step without this session's environment.

## End

`next` only when every line of the plan is done:

```bash
node scripts/loop/done.mjs implement <n> next --passed "<command>"... [--problem "<found and not fixed>"]... --propose pull-request-body=.loop/<n>/pull-request.md
node scripts/loop/done.mjs implement <n> blocked --reason "plan step not done: <the step>: <what stops it>"
```
