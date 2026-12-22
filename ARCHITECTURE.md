# Architecture

Bootstrap is a modular monolith: one .NET host (`src/Bootstrap.Server`) that loads modules, a React SPA (`apps/web`), PostgreSQL and Mailpit, all started by the Aspire AppHost (`src/Bootstrap.AppHost`).

This page lists the quality goals and the stakeholders, which appear in no other file, check or decision. The last section gives the file or the command for every other fact.

## Quality goals

| Priority | Goal | What it means here |
| --- | --- | --- |
| 1 | Changeable by a newcomer, person or agent | One command to run (`aspire start`) and one to check (`aspire do ci`). Module boundaries are tests, and the architecture views are generated from the code |
| 2 | Correct under failure | A change and its event are stored in one transaction. A stopped database or mail server delays a mail and keeps it. A request ends at its timeout (`docs/chaos.md`) |
| 3 | Observable | The telemetry the API promises is a catalog, and a test fails when the code doesn't emit it |
| 4 | Checks that only tighten | Warnings are errors, no suppression baselines, and coverage floors, health floors and Sonar thresholds that can only move one way |

## Stakeholders

| Who | Expects |
| --- | --- |
| A developer or an agent new to the repository | To find where a change goes, run it, and know which checks and decisions apply (`node scripts/ask.mjs`, `node scripts/check-decisions.mjs --for <path>`) |
| The maintainers (`bootstrap-maintainers` in the event catalog) | A pipeline that says whether a change can merge, and decision records that say why things are the way they are |
| A person using the app | Lists that load or say why not, and one mail per assignment or completion |

## Pointers

| Topic | Source |
| --- | --- |
| The app and its features | `README.md` |
| The words of a module, and of the web | `src/Modules/<Name>/GLOSSARY.md`, `apps/web/GLOSSARY.md` |
| The projects and their purpose | `Bootstrap.slnx` and the `Description` of each project |
| The intended dependencies between projects and between layers, held by `test-architecture` | `architecture.json` |
| Dependencies between projects and resources | `docs/modules.mmd` |
| The context map and the events between modules | `docs/model/context-map.mmd`, `docs/model/events.mmd` |
| The HTTP and event contracts | `docs/contracts/openapi.json`, `docs/contracts/asyncapi.json` |
| The resources that run and their dependencies | `src/Bootstrap.AppHost/AppHost.cs` |
| The checks and the reason for each | `node scripts/verify.mjs --list` |
| The reason for a rule or a design | `docs/decisions/`, or `node scripts/check-decisions.mjs --for <path>` |
| The practices as applied here | `docs/practices/` |
| Behaviour when a dependency fails | `docs/chaos.md` |
| The look of the web | `DESIGN.md` |
