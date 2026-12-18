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
