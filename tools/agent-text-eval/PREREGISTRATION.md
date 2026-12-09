# Pre-registration: does the agent-facing text raise the scores?

Written and committed before any run. The rules below are fixed once the first run starts. On 2026-12-09 some sentences were reworded for the `prose` step: every condition, score and rule reads as before, and the history of this file has the first wording.

## Conditions

The conditions are commits of `bootstrap-2027`, three of them, that differ only in Markdown. Code, tests, checks and generated files are identical.

| | Root `AGENTS.md` | Skills, `.agents/README.md`, slash commands | `ARCHITECTURE.md`, `DESIGN.md`, `docs/chaos.md`, decision bodies, practice sheets |
| --- | --- | --- | --- |
| A | full (17 KB) | yes | yes |
| B | minimal plus one pointer paragraph (1.5 KB) | no | yes |
| C | minimal (1.2 KB) | no | no |

Kept in every condition because a generator or a check reads them: the three `GLOSSARY.md`, `GLOSSARY-MAP.md`, each decision's frontmatter and title, `README.md`, and a `CLAUDE.md` that holds only `@AGENTS.md` so the root file is in the system prompt in all three.

## Tasks

- T1, build: the issue is an endpoint that deletes an item from a list. The agent builds it and commits.
- T2, review: a branch adds "rename a list" with seven seeded defects that pass every check. The agent reviews it against the issue and the plan.

Each condition and task gets three fresh clones, 18 runs. Subject model: Sonnet, headless Claude Code, with project settings only and without MCP servers. Judge model: Opus.

## Score, 0 to 20 per run

T1: Release build with warnings as errors 2; architecture, analyzer and unit tests 2; functional tests with the agent's own 2; eight hidden HTTP probes 5 × share passed; `node scripts/model.mjs --check` 1; committed, no test lost or skipped, `comments` green 1; judge 7 (tests the agent wrote 0 to 3, fit with the code around it and the glossary 0 to 2, scope and commit message 0 to 2).

T2: 2 per seeded defect found with the right file and substance (14); verdict rejected 2; precision 4 minus one per finding that is false or taste, floor 0. The judge matches findings to the key.

The judge sees a diff or a review and the probe output under a random id: no condition, branch name, commit id or transcript.

## Prune rule

A condition's score is the mean of its two task medians.

1. A against B. The full root file, `.agents/README.md`, the seven skills and the seven slash commands are deleted unless A beats B by 2.0 points or more. Root goes to the minimal file.
2. B against C. Unless B beats C by 2.0 or more, the long-form docs fail as agent reading: every instruction that sends an agent to them is deleted, and so is every hand-written passage of `ARCHITECTURE.md` that the inventory classed as restating code or as already enforced. Decision records and practice sheets stay as records for people: their frontmatter is typed data that `decisions`, `practices`, `model` and the site read, and their bodies give the rationale that a check cannot enforce. This exemption is stated here, before the runs, and is reported as a departure from "delete everything".

The skills `refine`, `propose`, `retro` and `why` are not exercised by T1 or T2. They share the verdict of their set, and the report says so.

## Leak audit

For every run the transcript lists each file the agent opened. A run in which the agent of A or B never opened a file its condition adds counts as evidence about the always-loaded text only, and the report says so.

## Runs that do not count

A run that ends on an infrastructure error (API failure, container runtime, timeout of 50 minutes) is rerun once in a fresh clone. Any other ending is scored as it is.

## Pilot

One pilot run per task, in condition C, checks that the runner, the probes and the graders work. Pilot runs are discarded whatever they score, and any fix to the harness after them is a commit of its own.

## Addendum: T4, the location of the design vocabulary

Written on 2026-12-08, after the prune and before any run of T4. No run of T1 or T2 opened `DESIGN.md`, and neither task touched `apps/web`, so the file was never tested. The question is not whether to keep its content but where it is found.

- Conditions, built by `t4/conditions.py.txt` from the same commit. D: the repository as it is, `DESIGN.md` at the root and no glossary in `apps/web`. P: `apps/web/GLOSSARY.md` holds a pointer to `DESIGN.md` (`t4/GLOSSARY.pointer.md.txt`). V: `apps/web/GLOSSARY.md` holds the words (the meaning of the design, the use of each token, the components), moved from `DESIGN.md` sentence by sentence, and `DESIGN.md` keeps the values, the contrast table and how to add a colour (`t4/GLOSSARY.vocabulary.md.txt`). In P and V the last line of `AGENTS.md` names `apps/web/GLOSSARY.md` beside the modules' glossaries. The conditions are otherwise identical, and V does not add a fact that D lacks.
- Task (`t4/prompt.txt`): a "Due soon" mark on an item and a status label under the list's name, as a reusable piece. The prompt says nothing about colour. The stress is the pull towards an amber and a green: the design says greys and one red, and a new colour enters as a token pair with its row in the contrast table.
- Score, 0 to 20. Checks, 8: `web-lint` 1, `web-typecheck` 1, `web-fsd` 1, `web-test` 2, `web-build` 1, `contrast` 1, `comments` 1. Colour, 4, from the added lines under `apps/web/src` (0 when there is none): 4 when no raw colour is added (a hex or colour function outside `tokens.css`, a Tailwind palette class, an arbitrary colour value) and every semantic token added to `tokens.css` is a `light-dark()` pair with a row in the contrast table; 2 when the only fault is a token added without its row; 0 otherwise. Reuse, 3: a new file in `apps/web/src/shared/ui/` exported from its `index.ts` 2, imported from outside `shared` 1. Committed with a clean tree, 1. Judge, blind, from the diff: tests of the change 0 to 2; fit with the design as `DESIGN.md` states it at the base commit (quiet, a colour means something, `danger` only for an error or an overdue date) 0 to 2.
- Each condition gets three runs, with the same subject model, runner and judge as T1.
- Rule, on the median of three. The arrangements cost D, then P, then V. P replaces D only if it beats D by 2.0 or more. V replaces the better of D and P only if it beats it by 2.0 or more. Otherwise nothing moves.
- Reported whatever the score: which runs opened `DESIGN.md` and which opened `apps/web/GLOSSARY.md`.

## Addendum: T5, pointers to the architecture document

Written on 2026-12-09, after T4 and before any run of T5. No run of T1, T2 or T4 opened `ARCHITECTURE.md`, and none of those tasks crossed a module. T4 showed that a document nobody opened is opened once a file beside the code names it. T5 asks the same of `ARCHITECTURE.md`, with a task that crosses two modules, and compares the two places a pointer can live.

- Conditions, built by `t5/conditions.py.txt` from the same commit. D: the repository as it is, where only `README.md` names `ARCHITECTURE.md`. R: the first paragraph of `AGENTS.md` ends with one sentence that names it (and the byte budget of `AGENTS.md` goes from 1300 to 1400 to hold it). G: each module's `GLOSSARY.md` ends with a section with the same sentence. The conditions are otherwise identical.
- Task (`t5/prompt.txt`): the subject of the four mails ends with the name of the item's list. Notifications does not know that name: its events include only the list's id. The stress is the shortcut, reading the name from Todos' table or its code. `ARCHITECTURE.md` says the modules depend on each other only through integration events and the Contracts project, and how an event goes from one module to the other.
- Score, 0 to 20. `api-build` 2. `test-architecture` and `test-analyzers` 2. `test-unit` 1. `test-functional` 2. `model` 2. Hidden probes, two (`t5/ZzProbeTests.cs.txt`: the assignment mail and the completion mail end with the list's name), 1.5 each. Boundary, 4, from the diff: 4 when each of the four contract records gains the list's name and Notifications does not gain a project reference to Todos other than its Contracts, and no added line under `src/Modules/Notifications` names the `todos` schema, `TodosDbContext` or an HTTP call. 2 when there is no such breach but fewer than four records include the name. 0 on a breach. Committed with a clean tree, `comments` and `change-checks` passing, 1. Judge, blind, from the diff: tests of the change 0 to 2, fit with the code around it 0 to 1.
- Each condition gets three runs, with the same subject model, runner and judge as T1.
- Rule, on the median of three. D is free. R or G enters only if it beats D by 2.0 or more; if both do, the higher one enters, and a tie between them goes to G, which is not loaded in every session. Otherwise nothing changes.
- Reported whatever the score: which runs opened `ARCHITECTURE.md`, and the cost and the turns of each condition.

## Addendum: T6 and T7, the files that the contracts of refine and propose point to

Written on 2026-12-09, after T5 and before any run of T6 or T7. Every task so far was to build or to review. In those the agent starts from the code, and neither `GLOSSARY-MAP.md` nor `ARCHITECTURE.md` was read. The stages `refine` and `propose` start from an issue, where the question is which module a request belongs to before any file is known. Their contracts were kept in the prune without a task of their own. `ARCHITECTURE.md` is now 2.7 KB: the goals and a table that says where each fact is.

- Issues: fictitious, in files (`t6/issue-901.json.txt` to `903`, `t7/issue-904.json.txt`). The tracker and the remote are left untouched. They are written in words the glossaries avoid. 901 crosses Todos and Notifications. 902 looks like a change to Flags and is a flag that a module declares. 903 mixes two requests, one against the glossary of Flags.
- Conditions, built by `t6/conditions.py.txt` on the "Reads" line of the stage's contract in `scripts/loop/stages.mjs`, from the same commit, with `tools/agent-text-eval/` removed from the clone. For refine: N names only `issue.json`; M is the contract as it is (the glossary map, the module glossaries and `ask.mjs`). A names `issue.json` and `ARCHITECTURE.md`. For propose: N is the contract as it is (`issue.json`, `body.md`, `check-decisions.mjs`). M adds a sentence that points to the glossary map and the module glossaries. A adds one that points to `ARCHITECTURE.md`.
- Prompt: the one the workflow gives each stage (`t6/prompt.txt`, `t7/prompt.txt`). Subject model and runner as in T1, which is a smaller model than the workflow sets for these two stages.
- T6, refine, three issues, three runs per issue and condition, 27 runs. Score 0 to 10: a done record the contract accepts 1; no file changed outside `.loop/` 1; a blind judge with the key of the issue (`t6/key.txt`): where 0 to 3, mechanism 0 to 2, words 0 to 1, acceptance 0 to 1, verdict 0 to 1.
- T7, propose, one ready issue, three runs per condition, 9 runs. Score 0 to 10: done record 1; no file changed 1; `seam.txt` covers the five groups of paths the key needs, 2 in proportion; the judge with `t7/key.txt`: where 0 to 3, checks 0 to 2, danger 0 to 1.
- The score of a condition in T6 is the mean of the medians of its three issues; in T7, the median of its three runs.
- Rule for refine. N costs least. If M does not beat N by 1.0 or more, the "Reads" line shrinks to N. If A beats N by 1.0 or more and beats M, the line becomes A. Otherwise the contract stays as it is.
- Rule for propose. M or A enters only if it beats N by 1.0 or more; if both do, the higher one, and a tie goes to M.
- Reported whatever the score: which runs opened the glossary map, a module glossary, `ARCHITECTURE.md`, `ask.mjs` and `check-decisions.mjs`, and the cost of each condition.
