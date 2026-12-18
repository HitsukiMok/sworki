# Project reference

This file is the single source for pm-time: project facts, the team, how work is
split, and the specs. pm-time will not plan or create issues until every
`<FILL…>` is replaced, the sign-off box is ticked, and `pm.mjs check` passes.

Keep it up to date. When something here changes, run `pm.mjs check`, then
`pm.mjs sync` to update the issues.

## Project

| Field | Value |
| --- | --- |
| Name | SWorki: Working Student Job Matcher |
| Profile | standard |
| Repository | HitsukiMok/sworki |
| Default branch | dev |
| Production branch | main (release PRs from dev, merged by the PM only) |
| Deadline | 2026-11-30 |

## Team

One row per developer. GitHub must be the exact username, and each person must be
a collaborator on the repository. Aliases are other names people use in chat.
Role / lanes should use the lane keys below so tasks can be matched to people.

| Name | GitHub | Aliases | Role / lanes | Skills | Availability |
| --- | --- | --- | --- | --- | --- |
| Hizuki | @HitsukiMok | hizu | PM, DevOps and QA (OP), backup back end (BE) | C#, CI/CD | 12 h/week |
| Judh | @JudhBryceLbrb | judh | Front end (FE), QA | Razor, Bootstrap | 10 h/week |
| Nix | @nicole-partible | Nix | UI/UX (UX), front end (FE) | Figma, CSS | 10 h/week |
| Rehana | @sakisw3b | Rehana | Back end (BE), UI/UX (UX) | C#, EF Core | 12 h/week |

## Lanes

Parallel streams of work. The key becomes the task ID prefix (BE-S1-03).

| Key | Name | Label |
| --- | --- | --- |
| BE | Back end | lane:backend |
| FE | Front end | lane:frontend |
| UX | UI/UX | lane:design |
| OP | DevOps and QA | lane:devops |

## Sprints

Hackathon: checkpoints like M0 Foundations, M1 Core demo, M2 Polish and pitch
(due dates optional). Standard: sprints S1, S2… with a due date each. You may
rename this heading to "Sprints".

| Key | Name | Due |
| --- | --- | --- |
| S1 | Sprint 1 | 2026-11-17 |
| S2 | Sprint 2 | 2026-11-24 |
| S3 | Testing and fixes | 2026-11-27 |

## Tech stack

- ASP.NET Core MVC on .NET 10 with Razor views and custom CSS (the SideQuest design in `wwwroot/sq/css`); Bootstrap 5 dropped (approved by the PM, 2026-12-14)
- FullCalendar (free edition) for the weekly schedule grid (approved by the PM, 2026-11-06)
- Microsoft.AspNetCore.Mvc.Testing, test project only, for NUnit integration tests (approved by the PM, 2026-11-06)
- System.Security.Cryptography.Pkcs pinned to 10.0.14 to patch GHSA-846f-f764-76mx, pulled in through EF Core SqlServer (approved by the PM, 2026-11-06)
- ASP.NET Core Identity
- Entity Framework Core with Azure SQL Database (SQL Server LocalDB in development)
- NUnit (with NUnit3TestAdapter) (approved by the PM, 2026-12-19)
- GitHub Actions deploying to Azure App Service

## Spec documents

List every spec pm-time should read. Source is a file path in this repo, or
`inline` if you paste the document into a section of this file with the same
name (for example "## PRD"). Links to Google Docs cannot be read: export the doc
to markdown in the repo or paste it inline.

| Document | Source |
| --- | --- |
| FSD | docs/FSD.md |

Acceptance criteria must have IDs so tasks can reference them, written like:
`- **F-NN-ACn**: Given …, when …, then …`

## Definition of done

Run `pm.mjs dod --write` to draft this list from the rest of this file, or write
your own bullets. A tag like `_(Tech stack: .net · code)_` at the end of a line
shows where it came from and which tasks it applies to: `all`, `code`, `ui`
(tasks with screens) or `data` (tasks that change the database). Lines without a
scope apply to every task. Tags are left out of the issues.

- Use the profile default

## Sign-off

- [x] I reviewed every section of this file and it is correct. Hizu - 11/7/2026