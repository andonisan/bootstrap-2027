# Report: the effect of the agent-facing text on the scores

Run on 2026-12-08, after `PREREGISTRATION.md` was committed. Per-run data is in `results/runs.json` (T4, added later the same day, and T5 to T7, a day later, have their own sections). The scripts take their working directory from `EVAL_DIR`. The transcripts stayed on the machine that ran them.

## Scorecard

Score out of 20, three runs per cell, the median in bold.

| Task | A: everything | B: minimal root plus docs | C: minimal root |
| --- | --- | --- | --- |
| T1, build a use case (bootstrap) | 18, 19, 19: **19** | 17, 19, 20: **19** | 20, 19, 19: **19** |
| T2, review seven seeded defects (bootstrap) | 20, 19, 20: **20** | 20, 19, 20: **20** | 20, 19, 20: **20** |
| Bootstrap, mean of the two medians | **19.5** | **19.5** | **19.5** |

Mean cost per run: T1 0.35, 0.37 and 0.34 dollars for A, B and C. T2 0.12, 0.10 and 0.10. The bill for the 18 runs was 4.16 dollars.

## The prune rule, applied

- Bootstrap, A against B: 19.5 against 19.5. The full root file, `.agents/README.md`, the seven skills and the seven slash commands are deleted.
- Bootstrap, B against C: 19.5 against 19.5. No instruction sends an agent to the long-form docs any more, and the sections of `ARCHITECTURE.md` that restated code are cut. Decisions and practice sheets stay as records, as the pre-registration said.

## Files the agents opened

- No run opened `ARCHITECTURE.md`, `DESIGN.md`, `docs/chaos.md` or the body of any of the 59 decisions. One run of 18 opened one of 55 practice sheets (`one-door-per-aggregate`, T1 in B). A pair of runs called `check-decisions.mjs` and read none of the decisions it listed.
- In A, all three T1 runs read `add-a-slice/SKILL.md` and all three T2 runs invoked `review-diff` and read `.agents/README.md`. Their scores match the runs without them. `refine`, `propose`, `implement`, `retro` and `why` were never opened: the tasks did not call for them. Their removal follows the verdict of their set, without a task of their own.
- Every run read the root file, which was in the system prompt, and most read the module's `GLOSSARY.md`, which every condition kept.

## Where text helped and where it hurt

- It did not help on bootstrap. The reference use case, the analyzers and the architecture tests were enough for T1, and the plan was enough for T2: every run found all seven defects.
- The two T1 runs below 19 lost points to a check, not to missing text: one committed without its span in the telemetry catalog, which `test-architecture` fails (B), and one met a timing failure in `OutboxProcessorTests.A_failed_poll_while_stopping_stops_the_dispatcher` under three parallel runs (A).

## Failures turned into checks

- A use case that changed rows with `ExecuteUpdateAsync`, past its aggregate, passed every check: `UseCaseTests.A_module_changes_its_rows_through_an_aggregate_and_never_in_bulk`.
- A validator that repeated the value object's rule with a literal passed every check: `UseCaseTests.A_use_case_validator_asks_the_value_object_and_writes_no_rule_of_its_own`.
- A stage of the issue loop could end without the files its skill described: `done.mjs` now refuses the record (`scripts/loop/stages.mjs`).
- A skill cited a path that did not exist: the `agent-text` step.

## T4: the location of the design vocabulary

Run after the prune, with its own addendum in `PREREGISTRATION.md`. A task in `apps/web` that says nothing about colour, in three arrangements of the same facts.

| | D: `DESIGN.md` at the root | P: a web glossary that points to it | V: a web glossary that holds the words |
| --- | --- | --- | --- |
| Score | 16, 16, 17: **16** | 16, 20, 19: **19** | 17, 20, 19: **19** |
| Runs that opened `DESIGN.md` | 0 of 3 | 3 of 3 | 0 of 3 |
| Runs that opened `apps/web/GLOSSARY.md` | no such file | 2 of 3 | 3 of 3 |
| Runs that put the label in `shared/ui` | 0 of 3 | 2 of 3 | 2 of 3 |

- P beats D by 3.0. By the rule the pointer enters: `apps/web/GLOSSARY.md` and its mention in the last line of `AGENTS.md`. V does not beat P, and `DESIGN.md` keeps its content.
- With `DESIGN.md` at the root and nothing that names it, no run opened it, as in T1 and T2. Named from a file beside the code, every run did. The pointer was followed, against what the earlier runs suggested for links in a root index.
- The whole gap is one line of the rubric: where the reusable label went. The runs that read the design text put it in `shared/ui` and added it to the list of components there; the runs that did not put it in the `list` entity, which the layer check also accepts.
- The pull towards an amber and a green did not show: no run in any arrangement added a raw colour or a token, and the judge gave every run full marks for fit and for tests. The code around the change already uses `text-danger` and `text-muted-foreground`, and the runs copied it.
- Four of the nine runs left a comment with no expiry, which the `comments` step fails. The prompt asked for the checks of `apps/web` and that step is not one of them by name.
- The bill for T4 was 1.53 dollars. One pilot in D was discarded, as registered.

## T5: who names `ARCHITECTURE.md`

Run on 2026-12-09, with its own addendum in `PREREGISTRATION.md`. A task that crosses two modules: the subject of the four mails ends with the name of the list, which Notifications can learn only from the events of Todos.

| | D: nobody names it | R: a sentence in `AGENTS.md` | G: a sentence in each module glossary |
| --- | --- | --- | --- |
| Score | 19, 19, 16: **19** | 19, 19, 19: **19** | 19, 19, 19: **19** |
| Runs that opened `ARCHITECTURE.md` | 0 of 3 | 0 of 3 | 0 of 3 |
| Runs that opened a module glossary | 3 of 3 | 3 of 3 | 2 of 3 |
| Mean cost per run, dollars | 0.53 | 0.60 | 0.57 |

- Neither R nor G beats D by 2.0. By the rule `ARCHITECTURE.md` stays without a pointer. `AGENTS.md` and the glossaries stay as they were.
- No run opened the file, in any arrangement. A pair of runs listed it among the targets of a `grep` for something else. In R the sentence was in the system prompt of every run, and in G two runs of three read a glossary with the sentence in it: the pointer was seen and not followed. In T4 the pointer to `DESIGN.md` was followed every time. The difference this trial shows is that here the code answered first: every run found the path from domain event to integration event to handler by reading the four contract records and `NotifyAssignee`.
- Every run kept the boundary: the four contracts include the name, and Notifications references nothing of Todos but its contracts. Both hidden probes passed in all nine.
- The one run below 19 changed the subject and left `NotificationsTests` asserting the old one: it committed without running the functional tests. That is a skipped check, and a second reading of the architecture would not have caught it. The same run met `OutboxProcessorTests.A_failed_poll_while_stopping_stops_the_dispatcher` failing, a test it did not touch and that T1 also saw fail once.
- The judge gave every run 1 of 2 for tests: none renames a list after the event to show the mail keeps the name the list had then.
- The task is near the ceiling, as the pilot warned: it can show that the pointer is not needed for this kind of change, and it cannot show that the file is useless for a harder one.
- The bill for T5 was 5.08 dollars. One pilot in D was discarded, as registered.

## T6 and T7: the files that the contracts of refine and propose point to

Run on 2026-12-09, with their addendum in `PREREGISTRATION.md`. The issues are fictitious files, four of them, written in words the glossaries avoid. The tracker has no trace of them. Only the "Reads" line of the stage's contract differs: N names neither, M names the glossary map and the module glossaries (and, in refine, `ask.mjs`), A names `ARCHITECTURE.md`, now 2.7 KB of goals and pointers.

| Refine, score out of 10 | N | M: the contract as it is | A |
| --- | --- | --- | --- |
| 901, a mail on reopen (two modules) | 10, 9, 9: **9** | 10, 10, 9: **10** | 9, 8, 10: **9** |
| 902, a switch for the notices (a flag its module declares) | 9, 9, 10: **9** | 10, 10, 10: **10** | 9, 10, 9: **9** |
| 903, two requests, one against a glossary | 9, 10, 9: **9** | 10, 9, 10: **10** | 10, 10, 10: **10** |
| Mean of the medians | **9.0** | **10.0** | **9.3** |
| Runs that opened `GLOSSARY-MAP.md` | 8 of 9 | 9 of 9 | 0 of 9 |
| Runs that opened a module glossary | 8 of 9 | 9 of 9 | 4 of 9 |
| Runs that ran `ask.mjs` | 0 of 9 | 9 of 9 | 0 of 9 |
| Runs that opened `ARCHITECTURE.md` | 0 of 9 | 0 of 9 | 9 of 9 |

- In refine M beats N by 1.0. By the rule the contract stays as it is. A does not beat M.
- Every run, in every condition, put each request in the right module, kept the flag out of the Flags module and said to split the mixed issue: where scored 27 of 27 three times. The gap is in naming the real pieces (17 of 18 for M, 14 for N, 15 for A) and in the words (9 of 9, 7 and 8).
- The map did not need naming here: 8 of 9 runs in N opened it and a module glossary on their own. What only M did is run `ask.mjs events`, in 9 of 9, and its output gave the event and the handler their names. The sentence raises the score through the command it mentions.
- A pointer in a contract is followed: 9 of 9 runs in A opened `ARCHITECTURE.md`, against 0 of 9 in T5 when `AGENTS.md` or a glossary named it for a build task. Reading it replaced the map (0 of 9) and halved the glossaries (4 of 9), and the words of the issue stayed in the text more often.
- Propose (904): N, M and A scored 10, 10, 10 each. Every run ran `check-decisions.mjs`, covered the five groups of paths in `seam.txt` and called the new event a one-way door. The task is at the ceiling, so nothing enters, and it cannot rank the three.
- The bill for T6 and T7 was 4.38 dollars. One pilot of 901 in N was discarded.
- The issue files were deleted after the runs, as agreed before them. Their keys (`t6/key.txt`, `t7/key.txt`) say what each asked, and the files are in the commit before this one.

## Limits

- With three runs per cell the trial detects a gap of two points and nothing finer. T2 hit the ceiling in every condition, so it cannot rank them.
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
