# Timed test guide (NFR-03)

We want to know if a first-time user can do two jobs in SWorki in **under 5 minutes each**, on a phone-sized screen, with no help. This guide tells you how to run the test and what to send back. It takes about 15 minutes in total.

## Who should do this

The best tester is someone who **has not used SWorki before**. If you built these screens, ask a friend or classmate to be the tester. You hold the stopwatch and stay quiet.

## What you need

- A phone. Or a laptop using Chrome's phone view (see below).
- A stopwatch (your phone's clock app is fine).
- This link: **https://sworki-preview-da4appdev.azurewebsites.net**

**No phone? Use Chrome's phone view:**
1. Open the link in Chrome on a laptop.
2. Press `F12` (or `Ctrl + Shift + I`). A panel opens.
3. Click the small phone-and-tablet icon at the top left of that panel.
4. At the top of the page, set the width to **360** and the height to **780**.

If the site is slow to open the first time, wait up to a minute and refresh. It "sleeps" when no one uses it. **Open it once before you start the stopwatch.**

## Important: use made-up details only

Do **not** use your real name, real email or real school ID. Use fake details like the ones below. This is required by the Data Privacy Act (RA 10173).

---

## Test 1: Student enters a full weekly schedule

**Before you start the stopwatch,** create the account:
1. Open the link and choose **Sign up**.
2. Choose **I'm a working student**.
3. Use these details:
   - Name: `Test Student <your initials>`
   - Email: `tester.<your initials>.<today's date>@iskolarngbayan.pup.edu.ph` (for example `tester.jd.1219@iskolarngbayan.pup.edu.ph`). It must end in `@iskolarngbayan.pup.edu.ph`.
   - Password: something like `Tester#2026` (at least 8 characters, with a capital letter, a small letter, a number and a symbol).
4. Finish signing up, and fill in the profile with fake details if asked.

**Start the stopwatch** when the tester is told the task below and their finger is on the screen.

Read this to the tester:
> "Enter this class schedule into the app, then set your work preferences. Tell me when you're done."

The class schedule to enter (print it or show it on another screen):

| Day | Class | Time |
|---|---|---|
| Monday | MATH 101 | 8:00 AM – 10:00 AM |
| Monday | ENG 102 | 1:00 PM – 3:00 PM |
| Tuesday | SCI 103 | 9:00 AM – 12:00 PM |
| Wednesday | MATH 101 | 8:00 AM – 10:00 AM |
| Wednesday | PE 104 | 3:00 PM – 5:00 PM |
| Thursday | SCI 103 | 9:00 AM – 12:00 PM |
| Friday | ENG 102 | 1:00 PM – 3:00 PM |
| Saturday | HIST 105 | 8:00 AM – 11:00 AM |

Work preferences to set:
- Can work from **8:00 AM** to **9:00 PM**
- Travel time: **30 minutes**
- Maximum hours a week: **20**
- Where: **Either** (on-site or remote)

**Stop the stopwatch** when all 8 classes show on the weekly grid and the preferences are saved.

---

## Test 2: Employer posts a job with shifts

Use a **different tester** if you can, or the same one.

**Before you start the stopwatch,** create the account:
1. Sign out (or open the link in a private or incognito window).
2. Choose **Sign up**, then **I'm hiring**.
3. Use these details:
   - Name: `Test Employer <your initials>`
   - Email: `tester.emp.<your initials>.<today's date>@example.test`
   - Password: something like `Tester#2026`
4. Fill in the company profile with fake details, for example company `Test Cafe <your initials>` and address `123 Sample St, Test City`.

**Start the stopwatch** when the tester is told the task below.

Read this to the tester:
> "Post this job so students can apply. Tell me when you're done."

The job to post:
- Job title: **Weekend Barista**
- Shifts: **Saturday 1:00 PM – 5:00 PM** and **Sunday 1:00 PM – 5:00 PM**
- Schedule type: **Flexible** (the student picks which shifts to work)
- Pay: **₱100 per hour**
- Openings: **1**
- Required skill: **Customer service** (or any skill the app suggests)
- Work setup: **On-site**

**Stop the stopwatch** when the job shows up in **My Listings**.

---

## Rules while timing

- **Don't help.** No hints, no pointing. If the tester asks a question, say "do what you think is right".
- If the tester is completely stuck for **2 minutes**, stop the test and write down where they got stuck. That counts as a fail.
- Write down anything that confused them, even if they finished in time.

## What to send back

Send this to the project manager (or comment it on GitHub issue #20):

```
Tester: <first name only, or "Tester A">
Device: <phone model and browser, or "Chrome phone view 360x780">

Test 1 – Student schedule
  Time: <minutes:seconds>
  Finished without help? <yes / no>
  Where they got confused: <notes or "none">

Test 2 – Employer job post
  Time: <minutes:seconds>
  Finished without help? <yes / no>
  Where they got confused: <notes or "none">
```

**Pass** means finished in under 5:00 without help. Anything else is a **fail**. Every fail, and every confusing spot, can become a bug report.

Don't send screenshots that show real names, emails or student IDs.
