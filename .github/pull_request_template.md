<!--
Base branch: dev (only the PM's release PRs target main).
Title: <TASK-ID>: <issue title>
Tick a box only if it's true right now. If a box stays unticked, say why on the same line.
-->
Closes #

## What
- <each change, with the FR / AC / NFR ID it satisfies>

## Acceptance criteria
- [ ] <AC ID>: <how it's met, and which test proves it>

## Test plan
- [ ] <each test-plan line from the issue>: <the test name, or the manual check done>

## Checked locally
- `dotnet build SWorki.slnx`: <result>
- `dotnet test SWorki.slnx`: <passed / failed counts>
- CI run: <link>

## Definition of done (copied from the issue)
- [ ] <every DoD line from the issue>

## Protected files
- [ ] This PR does not touch `docs/`, `ref.md`, `.github/` or `.pm/`, or the project manager approved it: <link or "n/a">

## Not done / questions
- <anything left, any TODO(question), or "None">
