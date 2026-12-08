# Pre-registration: does the agent-facing text earn its context?

Written and committed before any run. Nothing below changes after the first run starts.

## Conditions

Three commits of `bootstrap-2027` that differ only in Markdown. Code, tests, checks and generated files are identical.

| | Root `AGENTS.md` | Skills, `.agents/README.md`, slash commands | `ARCHITECTURE.md`, `DESIGN.md`, `docs/chaos.md`, decision bodies, practice sheets |
| --- | --- | --- | --- |
| A | full (17 KB) | yes | yes |
| B | minimal plus one pointer paragraph (1.5 KB) | no | yes |
| C | minimal (1.2 KB) | no | no |

Kept in every condition because a generator or a check reads them: the three `GLOSSARY.md`, `GLOSSARY-MAP.md`, each decision's frontmatter and title, `README.md`, and a `CLAUDE.md` that holds only `@AGENTS.md` so the root file is in the system prompt in all three.

## Tasks

- T1, build: an issue asks for an endpoint that deletes an item from a list. The agent implements it and commits.
- T2, review: a branch adds "rename a list" with seven seeded defects that pass every check. The agent reviews it against the issue and the plan.

Three fresh clones per condition and task, 18 runs. Subject model: Sonnet, headless Claude Code, project settings only, no MCP servers. Judge model: Opus.

## Score, 0 to 20 per run

T1: Release build with warnings as errors 2; architecture, analyzer and unit tests 2; functional tests with the agent's own 2; eight hidden HTTP probes 5 × share passed; `node scripts/model.mjs --check` 1; committed, no test lost or skipped, `comments` green 1; judge 7 (tests the agent wrote 0 to 3, fit with the code around it and the glossary 0 to 2, scope and commit message 0 to 2).

T2: 2 per seeded defect found with the right file and substance (14); verdict rejected 2; precision 4 minus one per finding that is false or taste, floor 0. The judge matches findings to the key.

The judge sees a diff or a review and the probe output under a random id: no condition, branch name, commit id or transcript.

## Prune rule

A condition's score is the mean of its two task medians.

1. A against B. The full root file, `.agents/README.md`, the seven skills and the seven slash commands are deleted unless A beats B by 2.0 points or more. Root goes to the minimal file.
2. B against C. Unless B beats C by 2.0 or more, the long-form docs fail as agent reading: every instruction that sends an agent to them is deleted, and so is every hand-written passage of `ARCHITECTURE.md` that the inventory classed as restating code or as already enforced. Decision records and practice sheets stay as records for people: their frontmatter is typed data that `decisions`, `practices`, `model` and the site read, and their bodies hold the rationale no check can hold. This exemption is stated here, before the runs, and is reported as a departure from "delete everything".

The skills `refine`, `propose`, `retro` and `why` are not exercised by T1 or T2. They share the verdict of their set, and the report says so.

## Leak audit

For every run the transcript lists each file the agent opened. A run in which the agent of A or B never opened a file its condition adds counts as evidence about the always-loaded text only, and is reported as such.

## Runs that do not count

A run that ends on an infrastructure error (API failure, container runtime, timeout of 50 minutes) is rerun once in a fresh clone. Every other run is scored as it ended.

## Pilot

One pilot run per task, in condition C, checks that the runner, the probes and the graders work. Pilot runs are discarded whatever they score, and any fix to the harness after them is a commit of its own.
