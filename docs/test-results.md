# Test results

Results of the manual and scripted checks on the deployed preview app (`dev`).
Synthetic accounts only (RA 10173).

## OP-S2-02: cross-browser, mobile and timed usability check (#20)

- **Date:** 2026-12-18
- **Build:** `dev` at `c4de6a1` (after the front-end restyle, #62), preview app `sworki-preview-da4appdev`. A first pass on `0a7691c`, before #62, had the same pass results. Re-run on `3880aa4` (new Log in and Sign up pages, #65): Chrome and Edge, desktop and 360 px, 13/13 steps each.
- **Scope decision (project manager, 2026-12-18):** Chromium browsers only (Chrome and Edge). Firefox and Safari are not tested in this pass.
- **Method:** headless Chrome and Edge driven over the Chrome DevTools Protocol. Mobile is emulated at 360x780, device pixel ratio 3, touch on, with an Android user agent. No real phones were used.

### NFR-04: main flow and employer flow per browser

Steps run (FSD §5):
- **Employer:** sign up, then profile, then post a Flexible job with 2 shifts and a conflicting Fixed control job.
- **Student:** sign up with a school email, then profile and skill tags, then 11 classes plus work preferences, then Matched Jobs, then pick a shift and Apply (Pending), then the dashboard.
- **Employer:** Applicants, then Shortlist.
- **Student:** the dashboard shows Shortlisted.

| Browser | Version | Desktop (1366x900) | Mobile (360x780) |
|---|---|---|---|
| Chrome | 155.0.8059.39 | Pass (13/13 steps) | Pass (13/13 steps) |
| Edge | 159.0.4402.55 | Pass (13/13 steps) | Pass (13/13 steps) |
| Firefox | n/a | Not tested (out of scope) | Not tested (out of scope) |
| Safari | n/a | Not tested (out of scope) | Not tested (out of scope) |

What every run showed:
- No console errors.
- Every page returned HTTP 200.
- Student pages do not scroll sideways at 360 px. Employer pages do since #62: they are 654 px wide because the employer nav overflows (#63). Fixed in #69 and retested on the preview on 2026-12-19: no sideways scroll.
- Matched Jobs left out the conflicting control job, sorted by score and showed a reason on each card.

Observation: on the very first run, while the preview database was paused, two sign-up requests returned HTTP 500 after 18 to 25 seconds. They did not reproduce on any warm run. NFR-01 allows slow first requests, but an error page is more than slow.

### NFR-03: timed tasks at 360 px

How to run these: [timed-test-guide.md](timed-test-guide.md).

| Task | Target | Result |
|---|---|---|
| New student enters a full weekly schedule | under 5 min | Pass: 4:53 (teammate, phone) |
| New employer posts a job with shifts | under 5 min | Pass: 3:45 (teammate, iPhone Safari) |

Tester notes (2026-12-18):
- **Test 1:** after each saved class the page jumps back to the top, so the tester had to scroll down again for the next class (#66). Most of the time went into typing course codes and setting times. The pass is close to the 5-minute limit.
- **Test 2:** the fields and buttons were fine, but the shift start and end times have no visible labels, which was confusing (#67). On the phone, the employer profile form (Account settings) had overlapping labels and inputs (see bug H below).

Scripted reference timings (a bot, not the NFR-03 measure): a full schedule of 11 classes plus preferences took 12 to 14 s. A job with 2 shifts took 2.5 to 3.2 s.

### Usability problems found at 360 px (Chrome)

None of these stops the flow; all are filed as minor bugs. A to F were found on `0a7691c` and still reproduce on `c4de6a1`. G is new with #62.

| Ref | Problem | Issue |
|---|---|---|
| A | Student and employer top navs hide Settings, Sign Out and Profile off-screen with no scroll hint | #56 |
| B | Schedule weekly grid shows about 2.5 of 6 days | #57 |
| C | Student profile skill input pulls focus back and clears typed text | #58 |
| D | Post a shift silently ignores a skill that is not an exact tag name | #59 |
| E | Post a shift form resets its step and hides the focused field when the viewport resizes | #60 |
| F | Matched Jobs shift checkboxes say "Shift <id>" with no day or time | #61 |
| G | Employer pages are 654 px wide at 360 px because the employer nav overflows the page | #63 (fixed in #69, retested on the preview 2026-12-19: no sideways scroll at 360 px) |
| H | Employer profile form labels and inputs overlap on phones (found on a real iPhone) | No issue; fixed in #69, retested on the preview 2026-12-19: labels and inputs no longer overlap at 360 px |

## OP-S3-01: full regression pass (#21)

- **Date:** 2026-12-19
- **Build:** `dev` at `5562f6d` (includes the Figma restyle, #69), preview app `sworki-preview-da4appdev`. CI on that commit: `build-test` passed, 104 tests, 0 failed.
- **Method:** each acceptance criterion was run by hand against the deployed preview app over HTTPS, using HTTP requests with antiforgery tokens and synthetic accounts only (`qa.*`, RA 10173). The FR-05 cases used the exact class blocks, buffers and shifts from the FSD; about 60 test jobs were posted.
- **Result:** every FR-01 to FR-06 AC and every NFR has a result below. No failures, so no new bug issues. Not-tested items and observations are listed after the tables.

### Functional requirements

| ID | Result | What was checked |
|---|---|---|
| FR-01-AC1 | Pass | Student with an approved school email signed up, saved the profile, logged in and reached the student dashboard |
| FR-01-AC2 | Pass | Employer signed up, saved the profile, logged in and reached the employer dashboard |
| FR-01-AC3 | Pass | Email outside the approved domains, duplicate email, wrong password, unknown email and missing consent were each refused with an error and no account was created |
| FR-01-AC4 | Pass | Failed logins 1 to 4 showed the invalid message, the 5th showed "locked for 5 minutes", and the correct password was then refused. The 5-minute unlock was not waited out |
| FR-02-AC1 | Pass | The sign-up form offers only Student and Employer; posting `Role=Admin` is refused and creates no account |
| FR-02-AC2 | Pass | Student profile (student number, college, year level, skills) is accepted and opens again. Stored values were checked through the UI, not the database |
| FR-02-AC3 | Pass | Employer profile (company name, business type, contact number, address) is accepted. Same caveat on stored values |
| FR-02-AC4 | Not tested on the preview | No Admin login exists there. Self-registration cannot create an Admin (see AC1), and `DbInitializer` creates the Admin from `AdminSettings:Password` at startup. Covered by code reading only |
| FR-02-AC5 | Pass | See NFR-02: a wrong role gets 403 and an anonymous user is redirected to login, and the action does not run |
| FR-03-AC1 | Pass | Grid shows Monday to Saturday; classes, adjacent classes and the same time on different days saved |
| FR-03-AC2 | Pass | End equal to or before start, a partial overlap, a contained overlap and a Sunday class were refused and not saved |
| FR-03-AC3 | Pass | Earliest/latest time, buffer 0/30/60/90, weekly maximum and location mode saved and read back. A buffer of 45 and a latest time not after the earliest were refused |
| FR-03-AC4 | Pass | The calendar shows classes and free windows (checked against the entered classes and the 30-minute buffer) with a link to Matched Jobs |
| FR-04-AC1 | Pass | Valid Fixed and Flexible jobs saved as Active. A rate of 0 or below, a shift ending before it starts, overlapping shifts and no shifts were refused |
| FR-04-AC2 | Pass | On-site without an address was refused; on-site with an address saved; remote without an address saved |
| FR-04-AC3 | Pass | Fixed jobs are hidden if any shift conflicts and show no shift choice; Flexible jobs show "select at least N" and are hidden when fewer than N fit. Whether a Fixed apply stores every shift was not checked separately |
| FR-04-AC4 | Pass | Own job edited and closed; a closed job leaves the matched list; a second employer got 403 on Edit and Close of that job |
| FR-04-AC5 | Pass | An Active job that fits appears in the student's matched list, and the employer's list shows its applicant count (0, then 1 after an application) |
| FR-05-AC1 (T-01) | Pass | Mon 09:00 to 12:00 on-site with a 30-minute buffer before a 13:00 class is shown. Ending at 12:30 (touching) is shown; ending at 12:31 is hidden |
| FR-05-AC2 (T-02) | Pass | Mon 10:00 to 12:45 on-site is hidden |
| FR-05-AC3 (T-03, T-04) | Pass | On-site Mon 16:00 to 20:00 after a class ending 16:00 is hidden; starting 16:29 is hidden and 16:30 is shown. The remote version is shown |
| FR-05-AC4 (T-05) | Pass | With buffer 0, a one-minute overlap (12:59 to 13:01) is hidden; exactly touching shifts are shown |
| FR-05-AC5 (T-06, T-07) | Pass | Fixed with one conflicting shift is hidden. Flexible with Min_Shifts 1 is shown as "1 of 2 shifts fit", score 86 (50 + 25 × 0.5 + 15 + 10 × 100/120 = 85.8) |
| FR-05-AC6 (T-08) | Pass | A job over the weekly limit is hidden, including exactly at the limit (shown), a Flexible job whose minimum shifts exceed it, and hours from jobs where the student is already Hired |
| FR-05-AC7 (T-09) | Pass | A job with no required skills is shown and scored 98, the same as a job with all skills matched, so the skill factor is 1 |
| FR-05-AC8 (T-10) | Pass | Tue 06:00 to 08:00 is hidden; a shift starting exactly at the earliest time and one ending exactly at the latest time are shown; one minute outside either is hidden |
| FR-05-AC9 | Pass | All 7 displayed scores equal the weighted formula (50 skill + 25 shift fit + 15 location + 10 pay, rounded); the list is sorted by descending score |
| FR-05-AC10 (T-11) | Pass | After adding a conflicting class and refreshing, the Fixed job disappeared and a stale Apply was refused with a message; no application was created. A Flexible job with a conflicting shift was also refused |
| FR-06-AC1 | Pass | Apply on a fitting job created a Pending application; Apply on a job that no longer fits after a new class was refused |
| FR-06-AC2 | Pass | Flexible apply with no shifts or a shift from another job was refused; with valid shifts only those shifts were stored and the employer sees them |
| FR-06-AC3 | Pass | Pending to Shortlisted or Declined, Shortlisted to Hired or Declined; every other change (for example Pending to Hired) was refused |
| FR-06-AC4 | Pass | Withdrawing a Pending application made it Withdrawn; withdrawing a Shortlisted one was refused |
| FR-06-AC5 | Pass | Direct requests to change a Hired, Declined or Withdrawn application were all refused and the status stayed the same |
| FR-06-AC6 | Pass | After each status change a fresh load of the student tracker and the employer applicant list both showed the new status |

### Matcher test cases (CI)

| ID | Result | Test |
|---|---|---|
| T-01 to T-11 | Pass | One xUnit test per case (`T01_` to `T11_`, plus one extra for T-11), all in the 104 passing in the `build-test` run on `5562f6d` |

The same cases were also run by hand against the preview (see FR-05 above).

### Non-functional requirements

| ID | Result | What was checked |
|---|---|---|
| NFR-01 | Pass for page loads; 500-job case not tested | Median of 5 warm requests for nine student and employer pages, HTML only from a dev machine (not a 4G profile): 0.11 to 0.18 s, all under 3 s. The preview holds about 60 active jobs, so the 500-job matched list was not tested |
| NFR-02 | Pass | Passwords use ASP.NET Core Identity (checked in code; hashes cannot be tested from outside). Anonymous requests to 12 student and employer pages redirect to login; the wrong role gets 403 on GET and POST. A second employer got 403 on another employer's Edit, Applicants, Close and status change; a second student got 404 withdrawing another student's application. A POST without an antiforgery token gets 400. The preview runs on HTTPS |
| NFR-03 | Pass | Timed at 360 px: student schedule 4:53, employer job post 3:45 (see above) |
| NFR-04 | Pass in Chrome and Edge | See the OP-S2-02 results above. Firefox and Safari were left out of scope by the project manager on 2026-12-18 |
| NFR-05 | Pass | Sign-up without the consent box is refused. After a student applies, the employer sees only name, year, college and skills (no email or student number); an employer who has no application from the student sees nothing. A student can delete their account and then cannot log in |
| NFR-06 | Pass | About 60 jobs across 7 student schedules: no job that conflicts with a class block, including the buffer, was ever shown, and every job one minute inside a buffered class was hidden. The automated-test half is covered by T-01 to T-11 passing in CI |

### Not tested, and observations

- **FR-02-AC4:** the Admin seed script cannot be exercised from the preview (no Admin login). Code reading only.
- **FR-01-AC4:** the lock engages and refuses the correct password; the 5-minute unlock was not waited out.
- **NFR-01:** the 500-active-job matched list was not tested on the preview.
- **NFR-05, question for the project manager:** consent is required at sign-up but is not stored. `AccountController` records this as a PM decision in PR #33, because FSD 7.2 has no field for it. Rated Pass because the FSD only says users consent at sign-up.
- **Observation, not an AC:** employer pages showed "Applied Dec 18" on Dec 19 local time, probably a UTC date shown without conversion. Not filed.
- **Observation, not an AC:** a wrong role gets a bare 403 rather than the friendly access-denied page.
- **Observation, not an AC:** `MatchingService` has a `TODO(question)` for a Flexible job with Min_Shifts 0 (treated as 1). Not exercised, since the employer form requires 1 or more.
- **Not exercised:** a Flexible apply where the chosen shift exceeds the weekly hour limit; Apply by a student whose earlier application was Declined or Withdrawn; weak-password rejection text.
- **Test data left on the preview:** synthetic `qa.*` accounts (students and employers), about 70 "QA …" jobs and about 10 applications from this pass and from the Figma checks. They should be deleted by the project manager or a teammate with access to the preview database.
