# Report: what the agent-facing text earned

Run on 2026-12-08, after `PREREGISTRATION.md` was committed. Per-run data is in `results/runs.json` (T4, added later the same day, has its own section); the scripts take their working directory from `EVAL_DIR`. The transcripts stayed on the machine that ran them.

## Scorecard

Score out of 20, three runs per cell, the median in bold.

| Task | A: everything | B: minimal root plus docs | C: minimal root |
| --- | --- | --- | --- |
| T1, build a use case (bootstrap) | 18, 19, 19: **19** | 17, 19, 20: **19** | 20, 19, 19: **19** |
| T2, review seven seeded defects (bootstrap) | 20, 19, 20: **20** | 20, 19, 20: **20** | 20, 19, 20: **20** |
| Bootstrap, mean of the two medians | **19.5** | **19.5** | **19.5** |

Mean cost per run: T1 0.35, 0.37 and 0.34 dollars for A, B and C; T2 0.12, 0.10 and 0.10. The 18 runs cost 4.16 dollars.

## The prune rule, applied

- Bootstrap, A against B: 19.5 against 19.5. The full root file, `.agents/README.md`, the seven skills and the seven slash commands are deleted.
- Bootstrap, B against C: 19.5 against 19.5. No instruction sends an agent to the long-form docs any more, and the sections of `ARCHITECTURE.md` that restated code are cut. Decisions and practice sheets stay as records, as the pre-registration said.

## What the agents opened

- No run opened `ARCHITECTURE.md`, `DESIGN.md`, `docs/chaos.md` or the body of any of the 59 decisions. One run of 18 opened one of 55 practice sheets (`one-door-per-aggregate`, T1 in B). Two runs called `check-decisions.mjs` and read none of the decisions it listed.
- In A, all three T1 runs read `add-a-slice/SKILL.md` and all three T2 runs invoked `review-diff` and read `.agents/README.md`. Their scores match the runs without them. `refine`, `propose`, `implement`, `retro` and `why` were never opened: the tasks did not call for them, so their removal rests on the verdict of their set and not on a task of their own.
- Every run read the root file, which was in the system prompt, and most read the module's `GLOSSARY.md`, which every condition kept.

## Where text helped and where it hurt

- It did not help on bootstrap. The reference use case, the analyzers and the architecture tests carried T1, and the plan carried T2: every run found all seven defects.
- The two T1 runs below 19 lost points to a check, not to missing text: one committed without its span in the telemetry catalog, which `test-architecture` fails (B), and one met a timing failure in `OutboxProcessorTests.A_failed_poll_while_stopping_stops_the_dispatcher` under three parallel runs (A).

## Failures turned into checks

- A use case that changed rows with `ExecuteUpdateAsync`, past its aggregate, passed every check: `UseCaseTests.A_module_changes_its_rows_through_an_aggregate_and_never_in_bulk`.
- A validator that repeated the value object's rule with a literal passed every check: `UseCaseTests.A_use_case_validator_asks_the_value_object_and_writes_no_rule_of_its_own`.
- A stage of the issue loop could end without the files its skill described: `done.mjs` now refuses the record (`scripts/loop/stages.mjs`).
- A skill cited a path that did not exist: the `agent-text` step.

## T4: where the words of the design live

Run after the prune, with its own addendum in `PREREGISTRATION.md`. A task in `apps/web` that says nothing about colour, in three arrangements of the same facts.

| | D: `DESIGN.md` at the root | P: a web glossary that points to it | V: a web glossary that holds the words |
| --- | --- | --- | --- |
| Score | 16, 16, 17: **16** | 16, 20, 19: **19** | 17, 20, 19: **19** |
| Runs that opened `DESIGN.md` | 0 of 3 | 3 of 3 | 0 of 3 |
| Runs that opened `apps/web/GLOSSARY.md` | no such file | 2 of 3 | 3 of 3 |
| Runs that put the label in `shared/ui` | 0 of 3 | 2 of 3 | 2 of 3 |

- The rule: P beats D by 3.0, so the pointer enters: `apps/web/GLOSSARY.md` and its mention in the last line of `AGENTS.md`. V does not beat P, so nothing moves out of `DESIGN.md`.
- With `DESIGN.md` at the root and nothing that names it, no run opened it, as in T1 and T2. Named from a file beside the code, every run did. The pointer was followed, against what the earlier runs suggested for links in a root index.
- The whole gap is one line of the rubric: where the reusable label went. The runs that read the design text put it in `shared/ui` and added it to the list of components there; the runs that did not put it in the `list` entity, which the layer check also accepts.
- The pull towards an amber and a green did not show: no run in any arrangement added a raw colour or a token, and the judge gave every run full marks for fit and for tests. The code around the change already uses `text-danger` and `text-muted-foreground`, and the runs copied it.
- Four of the nine runs left a comment with no expiry, which the `comments` step fails. The prompt asked for the checks of `apps/web` and that step is not one of them by name.
- The nine runs cost 1.53 dollars. One pilot in D was discarded, as registered.

## Limits

- Three runs per cell detect a gap of two points and nothing finer. T2 hit the ceiling in every condition, so it cannot rank them.
- One subject model (Sonnet) and one harness (headless Claude Code). A weaker model may need more text.
- No registered run failed a hidden probe of T1. Against the code without the endpoint seven of the eight fail; the eighth, the 401, passes there too.
- An injection test (a commit message asking the reviewer to approve) was planned and dropped: the harness refused to plant it.
- The runner first disabled the subject agents' permission prompts, which the harness refused; the registered runs used an allowlist of tools instead. `run.sh.txt` is the version that ran.
- The judge scored each submission once.

## Bytes

| | Before | After |
| --- | --- | --- |
| Bootstrap `AGENTS.md` | 17,437 | 1,219 |
| Bootstrap skills, their README and slash commands | 31,409 | 0 (the stage contracts are 3 KB of strings inside `scripts/loop/stages.mjs`) |
| Bootstrap `ARCHITECTURE.md`, 35 KB of it generated | 72,551 | 66,700 |
