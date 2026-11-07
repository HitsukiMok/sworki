# **Functional Specification Document**

## **Document information**

| Field | Details |
| :---- | :---- |
| Application name | SWorki: Working Student Job Matcher |
| Proposal no. | 3 of 3 |
| Course | Application Development and Emerging Technologies |
| Instructor | Mr. Eugene Andrew Bato |
| Group name / no. | 2 |
| Version | 1.1 |
| Date submitted | 10/29/2026 (v1.0); 11/06/2026 (v1.1) |

**Group members (max. 4\)**

| Name | GitHub | Aliases | Role / lanes | Skills | Availability |
| :---- | :---- | :---- | :---- | :---- | :---- |
| Hizuki | @HitsukiMok | hizu | PM, DevOps and QA (OP), backup back end (BE) | C#, CI/CD | 12 h/week |
| Judh | @JudhBryceLbrb | judh | Front end (FE), QA | Razor, Bootstrap | 10 h/week |
| Nix | @nicole-partible | Nix | UI/UX (UX), front end (FE) | Figma, CSS | 10 h/week |
| Rehana | @sakisw3b | Rehana | Back end (BE), UI/UX (UX) | C#, EF Core | 12 h/week |

## **1\. Introduction**

### **1.1 Purpose**

SWorki is a web application that matches working students with part-time jobs whose shifts do not conflict with their class schedules. Students enter their weekly class schedule, employers post jobs broken into individual shifts, and the system lists only the jobs a student can attend without missing class, ranked by how well they fit. The group proposes it so that students can earn an income without having to choose between work and class.

### **1.2 Scope**

| In scope (will be built) | Out of scope (will not be built) |
| :---- | :---- |
| Manual weekly class schedule entry | Automated payroll processing |
| Job posts with individual shifts (Fixed or Flexible) | Full-time non-student job listings |
| Conflict-free job matching and ranking engine | Enterprise ERP or HR system integrations |
| Job applications with status tracking | Real-time chat, push notifications and ratings |
| School email sign-up (approved domains) and role-based access | Native Android or iOS app (the web app works in mobile browsers) |

### **1.3 Definitions, acronyms and abbreviations**

| Term | Meaning |
| :---- | :---- |
| FSD | Functional Specification Document |
| FR / NFR | Functional / Non-functional Requirement |
| MVP | Minimum Viable Product: the smallest version of the app that can be demonstrated end to end |
| CoR | Certificate of Registration, the PUP document that lists a student’s enrolled classes and schedule |
| Class block | One class meeting on the student’s weekly schedule: day, start time and end time |
| Shift | One work period of a job: day, start time and end time |
| Travel buffer | Minutes a student needs to get between class and work; the matcher adds it before and after each on-site shift |
| Match score | A 0–100 score that ranks the jobs that passed the conflict check (see FR-05) |

### **1.4 References**

- [https\://www\.researchgate.net/publication/394686377\_Part-Time\_Worker\_Part-Time\_Student](https://www.researchgate.net/publication/394686377_Part-Time_Worker_Part-Time_Students)s  
- Cruz, J. H. F. (2024). Working students’ academic performance on flexible learning. *World Journal of Advanced Research and Reviews*, *24*(2), 2320–2339. [https\://doi.org/10.30574/wjarr.2024.24.2.3607](https://doi.org/10.30574/wjarr.2024.24.2.3607)  
- Dotong, E., Ocampo, A. K., & Andoloy, M. J. (2025). Evaluating the Efficiency of Job Search Engines in Metro Manila’s BPO Industry: Insights from HR Professionals on Recruitment and Marketing Strategies. *Journal of Human Resource and Sustainability Studies*, *13*(03), 421–443. [https\://doi.org/10.4236/jhrss.2025.133021](https://doi.org/10.4236/jhrss.2025.133021)  
- [https\://www\.researchgate.net/profile/Gabriel-Noble-3/publication/386030924\_The\_Association\_Between\_Being\_Working\_Students\_to\_Academic\_Performance\_and\_Time\_Management\_A\_RESEARCH/links/67403f037ca4cb2842a0727c/The-Association-Between-Being-Working-Students-to-Academic-Performance-and-Time-Management-A-RESEARCH.pdf](https://www.researchgate.net/profile/Gabriel-Noble-3/publication/386030924_The_Association_Between_Being_Working_Students_to_Academic_Performance_and_Time_Management_A_RESEARCH/links/67403f037ca4cb2842a0727c/The-Association-Between-Being-Working-Students-to-Academic-Performance-and-Time-Management-A-RESEARCH.pdf)


## **2\. Problem statement and objectives**

### **2.1 Problem statement**

Many working students have to choose between work and class when their shifts and class schedules overlap, and some skip classes to keep their jobs. Job search sites list jobs with fixed schedules built for full-time workers and do not let a student filter by the hours they are free. A student has to check each listing against their class schedule by hand, and employers who could use part-time help have no easy way to reach students whose free hours match their shifts.

### **2.2 Proposed solution**

SWorki stores each student’s class schedule as time blocks and each job as a set of shifts. A matching engine removes every job whose shifts overlap a class (with travel time added), then ranks the remaining jobs by skill match, how many shifts fit, location preference and pay. Students apply to a matched job in one click, and employers review and update applications in their own dashboard.

### **2.3 Objectives**

The application aims to:

1. Show a student only jobs with zero overlap between the job’s shifts and the student’s classes, including the travel buffer the student sets, verified by automated tests.  
2. Let a student enter a weekly class schedule, and an employer post a job with its shifts, in under 5 minutes each without help.  
3. Return a ranked list of matched jobs within 3 seconds, with the reason for each match (skills, shifts and location) shown on every job card.

## **3\. Target users**

SWorki has three user types.

| User type | Description | What they need from the app | Access level |
| :---- | :---- | :---- | :---- |
| Working Student | A PUP student who works or wants to work part-time; uses a phone or laptop daily | Enter a class schedule, see jobs that fit their free hours, apply, and track applications | Own data only |
| Employer | A small business, campus office or company that hires students for part-time shifts | Post jobs with specific shifts and skill tags, review applicants, and update application status | Own job posts and the applications sent to them |
| Administrator | A university coordinator, played by the group in the MVP; accounts are created by a seed script, not through sign-up | Review uploaded Certificates of Registration, verify or reject students, and deactivate abusive accounts | Verification documents and account status of all users |

## **4\. Key features and functional requirements**

One row per feature. Priority: **Must** \= needed for the app to work, **Should** \= important but can wait, **Could** \= nice to have.

| ID | Feature | Description | User type | Priority |
| :---- | :---- | :---- | ----- | :---- |
| FR-01 | User sign-up and login | Students sign up with a school email from an approved list of university domains (PUP first); employers use any email. Everyone logs in with email and password. | Student, Employer, Admin | Must |
| FR-02 | Role-based onboarding | Users choose Student or Employer at sign-up and complete that role’s profile. Admin accounts are seeded, never self-registered. | Student, Employer | Must |
| FR-03 | Weekly class schedule entry | Students enter their classes on a weekly grid (day, start, end) and set their work hours, travel buffer and hour limit. | Student | Must |
| FR-04 | Job posting with shifts | Employers post a job with one or more shifts, an hourly rate, skill tags and an on-site or remote flag. | Employer | Must |
| FR-05 | Conflict-free job matching | Removes jobs whose shifts overlap the student’s classes, then ranks the rest by a 0–100 match score. | System, Student | Must |
| FR-06 | Applications and status tracker | Students apply to matched jobs; employers move each application to Shortlisted, Hired or Declined. | Student, Employer | Must |
| FR-07 | Student verification | Students upload their Certificate of Registration; an admin verifies or rejects it, and verified students get a badge. | Student, Admin | Should |
| FR-08 | Schedule import from CoR | Reads the class schedule from an uploaded CoR with OCR and pre-fills the weekly grid for the student to confirm. | Student | Could |
| FR-09 | Shift messaging | A simple message thread on each application between the student and the employer. | Student, Employer | Could |
| FR-10 | Email verification and personal email | Verification links for the school email and an optional personal email; notices go to the verified personal email when one is set. | Student | Should |

### **4.1 Requirement details**

FR-01 to FR-06 are needed for the MVP. FR-07 to FR-10 are built only if the Must features are finished and tested.

**FR-01: User sign-up and login**

### Acceptance criteria

- **FR-01-AC1**: Given a student provides a full name, password, and email ending in a domain on the approved list, when they sign up and log in with valid credentials, then the student dashboard is shown.
- **FR-01-AC2**: Given an employer provides a full name, password, and email, when they sign up and log in with valid credentials, then the employer dashboard is shown.
- **FR-01-AC3**: Given a student email is outside the approved domains, an email is already in use, or sign-up input or login credentials are invalid, when the operation is attempted, then an error message is shown.
- **FR-01-AC4**: Given five failed login attempts, when the fifth attempt fails, then the account is locked for five minutes.


* **Input:** Full name, school email (students) or any email (employers), and password.  
* **Processing:** ASP.NET Core Identity stores the password as a salted hash. A student’s email must end in a domain on the admin-managed approved list, which starts with PUP (@iskolarngbayan.pup.edu.ph) and can grow to other universities; employer accounts can use any email. Each email can belong to only one account, and students log in with their school email. After 5 failed logins the account locks for 5 minutes.  
* **Output:** The dashboard for the user’s role, or an error message for invalid input or wrong credentials.

**FR-02: Role-based onboarding**

### Acceptance criteria

- **FR-02-AC1**: Given a user signs up, when they choose an account role, then the available choices are Student and Employer.
- **FR-02-AC2**: Given the user chooses Student, when they complete the student profile, then student number, college, year level and skill tags are saved with the Student role, and the student is sent to the schedule screen first.
- **FR-02-AC3**: Given the user chooses Employer, when they complete the employer profile, then company name, business type, contact number and address are saved with the Employer role.
- **FR-02-AC4**: Given an Admin account is needed, when it is created, then it is created by the database seed script rather than self-registration.
- **FR-02-AC5**: Given a user attempts a page or action, when their role is not permitted, then that page or action does not run.


* **Input:** Role choice at sign-up (Student or Employer), then that role’s profile form: student number, college, year level and skill tags for students; company name, business type, contact number and address for employers.  
* **Processing:** Saves the role with the account and the matching profile record. The sign-up form offers only Student and Employer; admin accounts are created by a database seed script. Every page and action checks the user’s role before it runs.  
* **Output:** The role’s dashboard and menu. A new student is sent to the schedule screen (FR-03) first, because matching needs it.

**FR-03: Weekly class schedule entry**

### Acceptance criteria

- **FR-03-AC1**: Given a student enters each class’s course code, day, start time and end time on the Monday-to-Saturday grid, when each class ends after it starts and does not overlap another class, then the classes are saved as class blocks.
- **FR-03-AC2**: Given a class ends at or before its start time or overlaps another class, when it is submitted, then it is not saved.
- **FR-03-AC3**: Given a student enters work preferences, when saved, then the earliest and latest work times, travel buffer of 0, 30, 60 or 90 minutes, maximum weekly work hours, and On-site, Remote or Either preference are stored.
- **FR-03-AC4**: Given a student has saved classes and work preferences, when the weekly calendar is shown, then it displays classes and free time and provides a link to matched jobs.


* **Input:** For each class: course code, day of the week, start time and end time, entered on a Monday-to-Saturday grid. Work preferences: earliest and latest time the student can work, travel buffer (0, 30, 60 or 90 minutes), maximum work hours per week, and On-site, Remote or Either.  
* **Processing:** Checks that each class ends after it starts and does not overlap another class, then saves each class as a class block. Free time is not stored; the matcher works it out from the class blocks and preferences.  
* **Output:** A weekly calendar showing classes and free time, and a link to the matched jobs.

**FR-04: Job posting with shifts**

### Acceptance criteria

- **FR-04-AC1**: Given an employer enters a job’s title, description, hourly rate, skill tags, work mode, openings and one or more shifts, when the rate is above ₱0, each shift starts and ends on the same day, and the shifts do not overlap each other, then the job and shifts are saved and the job is Active.
- **FR-04-AC2**: Given an employer posts an On-site job, when it is saved, then the job includes an address.
- **FR-04-AC3**: Given an employer posts a Fixed job, when a student takes the job, then the student works every shift; given a Flexible job, then the student can pick shifts subject to the minimum number to take.
- **FR-04-AC4**: Given an employer owns a job, when they edit or close it, then their job can be edited or closed.
- **FR-04-AC5**: Given an Active job fits a student, when the matched jobs list and the employer’s job list are shown, then the job appears in the matched list and the employer’s list includes its applicant count.


* **Input:** Job title, description, hourly rate (₱), skill tags, On-site or Remote, address for on-site jobs, number of openings, and one or more shifts (day, start time, end time). The employer also sets the schedule type: Fixed (the student works every shift) or Flexible (the student picks shifts, with a minimum number to take).  
* **Processing:** Checks the fields (rate above ₱0, each shift starts and ends on the same day, shifts do not overlap each other), saves the job and its shifts, and sets the job to Active. Employers can edit or close their own jobs.  
* **Output:** The job appears in the matched jobs of students it fits, and on the employer’s job list with its applicant count.

**FR-05: Conflict-free job matching**

### Acceptance criteria

- **FR-05-AC1**: Given an On-site Monday shift from 09:00 to 12:00, a 30-minute travel buffer and a class at 13:00, when matching runs, then the job is shown because the buffered shift ends at 12:30.
- **FR-05-AC2**: Given an On-site Monday shift from 10:00 to 12:45, a 30-minute travel buffer and a class at 13:00, when matching runs, then the job is hidden because the buffered shift overlaps the class.
- **FR-05-AC3**: Given an On-site Monday shift from 16:00 to 20:00 and a class ending at 16:00 with a 30-minute travel buffer, when matching runs, then the job is hidden; given the same Remote shift, then it is shown because Remote shifts use no buffer.
- **FR-05-AC4**: Given an On-site shift overlaps a class by one minute and the travel buffer is zero, when matching runs, then the job is hidden.
- **FR-05-AC5**: Given a Fixed job has Monday shifts from 09:00 to 11:00 and 14:00 to 17:00, when one shift conflicts with class, then the job is hidden; given a Flexible job with those shifts and `Min_Shifts = 1`, then the job is shown with shift fit 0.5.
- **FR-05-AC6**: Given a job fits the schedule but would put the student over their weekly hour limit, when matching runs, then the job is hidden.
- **FR-05-AC7**: Given a job has no required skill tags, when its match score is calculated, then its skill match factor is 1.
- **FR-05-AC8**: Given a shift starts before the student’s earliest work time, when matching runs, then the job is hidden.
- **FR-05-AC9**: Given a job passes the hard filter, when its score and list position are calculated, then the score uses the specified weighted skill, shift-fit, location and pay factors, is rounded to a whole number from 0 to 100, and the list sorts by descending score with the newest job first for ties.
- **FR-05-AC10**: Given a student adds a class that conflicts with a job they were about to apply to, when the matched list refreshes and Apply is attempted, then the job disappears from the list and Apply is refused.


* **Input:** The student’s class blocks, work preferences and skill tags, and all Active jobs with their shifts and skill tags.  
* **Processing:** Runs the two-step algorithm described below: a hard filter that removes every job the student cannot attend without missing class, then a match score that ranks the jobs left.  
* **Output:** A list of matched jobs sorted by score. Each card shows the score and the reason, for example “3 of 4 skills · 5 of 6 shifts fit · Remote”.

**FR-05 step 1: hard filter**

A job is shown to a student only if it passes every check below. Times are compared in minutes from midnight, and two time ranges on the same day overlap when A.start \< B.end and B.start \< A.end.

* **Class conflict:** a shift fits only if no class block on the same day overlaps the range from (shift start − travel buffer) to (shift end \+ travel buffer). On-site jobs use the student’s travel buffer; remote jobs use 0\.  
* **Work window:** the shift starts no earlier than the student’s earliest work time and ends no later than their latest work time.  
* **Schedule type:** a Fixed job passes only if every shift fits. A Flexible job passes if at least Min\_Shifts of its shifts fit.  
* **Weekly hours:** the hours the job needs (every shift for a Fixed job; the Min\_Shifts shortest fitting shifts for a Flexible job), plus the hours of jobs the student is already hired for, do not exceed the student’s maximum hours per week.  
* **Status:** the job is Active, still has openings, and the student has not already applied to it.

**FR-05 step 2: match score**

Each job that passes step 1 gets a score from 0 to 100, and the list is sorted from highest to lowest, with the newest job first when scores tie.

| Factor | How it is computed | Weight |
| :---- | :---- | :---- |
| Skill match | Required skill tags the student has ÷ required skill tags (1 if the job requires none) | 50 |
| Shift fit | Fitting shifts ÷ total shifts (always 1 for a Fixed job that passed step 1\) | 25 |
| Location | 1 if the job’s work mode matches the student’s preference or the student chose Either, otherwise 0 | 15 |
| Pay | Hourly rate ÷ the highest hourly rate among the student’s matched jobs | 10 |

Score \= 50 × skill match \+ 25 × shift fit \+ 15 × location \+ 10 × pay, rounded to a whole number. The weights are stored as settings so the group can adjust them after testing.

**FR-05 implementation**

The matcher is a plain C\# class (MatchingService) with no database access inside it. The controller loads the student’s class blocks and preferences and the Active jobs with their shifts and skills through Entity Framework Core, passes them in, and gets back the sorted list. Results are computed on each request; at the expected size of a few hundred jobs this takes milliseconds, so no caching is needed. Overnight shifts are not allowed in the MVP, so every shift starts and ends on the same day.

**FR-05 acceptance tests**

These cases run as automated tests on every merge: T-01 to T-10 as xUnit unit tests and T-11 as an integration test. Unless stated, the student has a class on Monday 13:00–16:00, a 30-minute travel buffer and a work window of 07:00–22:00.

| ID | Case | Expected result |
| :---- | :---- | :---- |
| T-01 | On-site shift Monday 09:00–12:00 | Shown: with the buffer it ends at 12:30, before the 13:00 class |
| T-02 | On-site shift Monday 10:00–12:45 | Hidden: with the buffer it runs to 13:15 and overlaps the class |
| T-03 | On-site shift Monday 16:00–20:00 | Hidden: with the buffer the earliest start is 16:30 |
| T-04 | Remote shift Monday 16:00–20:00 | Shown: remote jobs use no buffer, so back-to-back is allowed |
| T-05 | On-site shift Monday 12:59–13:01, buffer set to 0 | Hidden: a one-minute overlap still counts |
| T-06 | Fixed job with shifts Monday 09:00–11:00 and Monday 14:00–17:00 | Hidden: one shift conflicts |
| T-07 | Flexible job with the same two shifts and Min\_Shifts \= 1 | Shown, with shift fit 0.5 |
| T-08 | Shift fits the schedule but puts the student over their weekly hour limit | Hidden |
| T-09 | Job with no required skill tags | Shown, with skill match counted as 1 |
| T-10 | Shift Tuesday 06:00–08:00 | Hidden: starts before the 07:00 work window |
| T-11 | Student adds a class that now conflicts with a job they were about to apply to | Job disappears from the list, and Apply rechecks and refuses |

**FR-06: Applications and status tracker**

### Acceptance criteria

- **FR-06-AC1**: Given a student clicks Apply on a matched job, when the current schedule is rechecked and the job still fits, then an application is created as Pending.
- **FR-06-AC2**: Given a student applies to a Flexible job, when applying, then the student’s selected shifts are included and checked against the current schedule.
- **FR-06-AC3**: Given an application is Pending, when the employer changes its status, then it can become Shortlisted or Declined; given it is Shortlisted, then it can become Hired or Declined.
- **FR-06-AC4**: Given a student withdraws a Pending application, when withdrawal is submitted, then it becomes Withdrawn.
- **FR-06-AC5**: Given an application is Hired, Declined or Withdrawn, when a status change is attempted, then the status cannot be changed.
- **FR-06-AC6**: Given an application’s status changes, when the student tracker or employer applicant list is opened or refreshed, then the application and its current status are shown.


* **Input:** A student clicking Apply on a matched job (for a Flexible job, with the shifts they will take); the employer choosing Shortlist, Hire or Decline; a student withdrawing a Pending application.  
* **Processing:** Rechecks the job against the student’s current schedule before saving, so a student cannot apply to a job that no longer fits, and creates the application as Pending. Allowed changes: Pending to Shortlisted, Declined or Withdrawn; Shortlisted to Hired or Declined. Hired, Declined and Withdrawn are final.  
* **Output:** The application and its status on the student’s tracker and on the employer’s applicant list. Changes show when the page is opened or refreshed.

**FR-07: Student verification**

* **Input:** The student’s Certificate of Registration (PDF or image, up to 5 MB) and the admin’s Verify or Reject decision with a reason.  
* **Processing:** Stores the file in Azure Blob Storage, sets the status to Pending review, and records which admin decided and when.  
* **Output:** A Verified badge on the student’s profile that employers see, or a rejection reason the student can act on.

**FR-08: Schedule import from CoR**

* **Input:** An uploaded Certificate of Registration.  
* **Processing:** Extracts course codes, days and times with Azure AI Document Intelligence (free tier) and maps them to class blocks.  
* **Output:** A pre-filled weekly grid that the student checks and edits before saving. Manual entry (FR-03) stays available if the import fails.

**FR-09: Shift messaging**

* **Input:** Text messages from the student or employer on an application.  
* **Processing:** Saves each message with its sender and time, linked to the application. Only the two parties can read the thread.  
* **Output:** A message thread on the application page, refreshed when the page is opened.

**FR-10: Email verification and personal email**

* **Input:** The link in a verification email, and a personal email address the student adds from their profile page.

* **Processing:** Sends a single-use link, valid for 24 hours, to the school email at sign-up and to a personal email when the student adds one, and marks each address verified when its link is opened. A student must verify their school email before applying to jobs. A personal email must be unique across all accounts and receives nothing until it is verified. Login stays with the school email.

* **Output:** A Verified label next to each confirmed address on the profile. Password resets and application status emails go to the verified personal email if there is one, otherwise to the school email.

## **5\. User flow**

The main path a working student takes through the app is below. The employer’s path (post a job, review applicants, update status) mirrors steps 4 and 5\.

**Main flow: Working student finds and applies for a conflict-free job**

1. The student signs up with their school email, chooses the Student role and fills in their profile and skill tags.  
2. The student enters their classes on the weekly grid and sets their work hours, travel buffer and maximum hours per week.  
3. The student opens Matched Jobs and sees only jobs with no class conflicts, sorted by match score, with the reason for each match.  
4. The student opens a job, picks shifts if the job is Flexible, and clicks Apply. The system rechecks the schedule and saves the application as Pending.  
5. The student tracks the application on their dashboard as the employer moves it to Shortlisted, Hired or Declined.

## **6\. Non-functional requirements**

These describe how well the app must work, not what it does. Keep each one measurable.

| ID | Category | Requirement |
| :---- | :---- | :---- |
| NFR-01 | Performance | Pages load within 3 seconds on 4G or campus Wi-Fi, and the matched jobs list returns within 3 seconds for up to 500 active jobs. The first request after the database has been idle can take longer, because the free Azure SQL tier pauses when unused. |
| NFR-02 | Security | Passwords are stored as salted hashes by ASP.NET Core Identity. Every page and action checks the user’s role, and users see only the data listed for them in 7.2. All traffic uses HTTPS, and forms are protected against cross-site request forgery. |
| NFR-03 | Usability | A new student can enter a full weekly schedule, and a new employer can post a job with its shifts, in under 5 minutes each without help, on a 360-pixel-wide phone screen. |
| NFR-04 | Compatibility | Works in current Chrome, Edge, Firefox and Safari on desktop and mobile. |
| NFR-05 | Data privacy | Follows the Data Privacy Act of 2012 (RA 10173): users consent to the processing of their schedule and documents at sign-up, employers see a student’s profile only after the student applies, and a student can delete their account and data at any time. |
| NFR-06 | Accuracy | The matcher never shows a job that conflicts with a class block, including the student’s travel buffer. Every rule in FR-05 is covered by an automated test that must pass before each deployment. |

## **7\. Technical overview**

### **7.1 Platform and tech stack**

| Item | Choice |
| :---- | :---- |
| Platform | Responsive web app (desktop and mobile browsers) |
| Front end | ASP.NET Core MVC Razor views, Bootstrap 5 and vanilla JavaScript; FullCalendar (free edition) for the weekly schedule grid |
| Back end | C\# ASP.NET Core MVC on .NET 10, Entity Framework Core, ASP.NET Core Identity; xUnit for unit tests |
| Database | Azure SQL Database free offer (serverless, auto-pauses when idle); SQL Server LocalDB during development |
| Hosting | Azure App Service, F1 Free plan, on an Azure for Students subscription; two apps on the same plan, each with its own free Azure SQL database: a preview app that GitHub Actions deploys on every merge to dev, and a production app deployed on every merge to main (move to the B1 plan if F1 is too slow) |
| External services / APIs | Azure Blob Storage for CoR uploads (FR-07); Azure Communication Services Email for verification links and notices (FR-10); Azure AI Document Intelligence only if FR-08 is built. All usage stays within the Azure for Students credit. |

### **7.2 Data requirements**

List the main data the app stores.

| Data | Fields stored | Who can access it |
| :---- | :---- | :---- |
| User Account | User\_ID, Full\_Name, Login\_Email (the school email for students), Login\_Email\_Verified\_At, Personal\_Email, Personal\_Email\_Verified, Password\_Hash, Role (Student / Employer / Admin), Is\_Active, Created\_At | Account owner, Admin; employers never see the personal email |
| Student Profile | Student\_ID\_Number, College, Year\_Level, Earliest\_Work\_Time, Latest\_Work\_Time, Travel\_Buffer\_Minutes, Max\_Hours\_Per\_Week, Location\_Preference (On-site / Remote / Either), Verification\_Status, CoR\_File\_URL | Student (owner), Admin; employers see name, college, year level, skills and badge only for students who applied to them |
| Class Block | Block\_ID, Student\_ID, Course\_Code, Day\_Of\_Week, Start\_Time, End\_Time | Student (owner), matching engine |
| Employer Profile | Employer\_ID, Company\_Name, Business\_Type, Contact\_Number, Business\_Address | Employer (owner), Admin; students see company name and address |
| Skill Tags | Skill (Skill\_ID, Name); Student\_Skill (Student\_ID, Skill\_ID); Job\_Skill (Job\_ID, Skill\_ID) | All signed-in users read the tag list; owners edit their own tags |
| Job Listing | Job\_ID, Employer\_ID, Title, Description, Hourly\_Rate, Work\_Mode (On-site / Remote), Address, Openings, Schedule\_Type (Fixed / Flexible), Min\_Shifts, Status (Active / Closed), Created\_At | Employer (owner), students, Admin |
| Job Shift | Shift\_ID, Job\_ID, Day\_Of\_Week, Start\_Time, End\_Time | Employer (owner), students, matching engine |
| Job Application | Application\_ID, Job\_ID, Student\_ID, Status (Pending / Shortlisted / Hired / Declined / Withdrawn), Applied\_At, Updated\_At; Application\_Shift (Application\_ID, Shift\_ID) for the shifts chosen | Applicant student, hiring employer, Admin |
| Approved School Domain | Domain\_ID, School\_Name, Email\_Domain (for example iskolarngbayan.pup.edu.ph), Is\_Active | Admin (manage); the sign-up check reads it |

## **8\. Feasibility and timeline**

### **8.1 Feasibility**

The group can finish the MVP before December because the stack is the one the group already uses in class (C\#, ASP.NET Core MVC, Entity Framework Core and SQL), the hosting is free, and the scope is limited to six Must features. OCR schedule import, messaging and ratings are not needed for the MVP, and the matching rules are fixed in this document so that they can be built and tested in one sprint.

### **8.2 Timeline**

| Phase | Main output | Target date | In charge |
| :---- | :---- | :---- | :---- |
| Planning and design | FSD v1.1, wireframes, database schema, GitHub repository and deployment pipeline | Nov 6–10 | Lardizabal (FSD, repository, pipeline); Partible and Sangil (wireframes); Sangil (schema) |
| Development (core features) | Sprint 1: FR-01 to FR-04 deployed. Sprint 2: FR-05 and FR-06 deployed, with the FR-05 tests passing | Sprint 1: Nov 11–17; Sprint 2: Nov 18–24 | Lobarbio and Partible (front end); Sangil (back end); Lardizabal (FR-05 tests, deployment) |
| Testing and fixes | Test results and bug fixes; Should features only if no Must bugs remain | Nov 25–27 | Lardizabal, Lobarbio and Sangil (QA testing) |
| Final presentation | Demo with seeded data, final documents | By Nov 30, or the date the instructor sets | All |

### **8.3 Constraints, assumptions and risks**

| Type | Description | How the group will handle it |
| :---- | :---- | :---- |
| Constraint | About 3.5 weeks remain before the December deadline. | Build only the six Must features (FR-01 to FR-06) first; FR-07 to FR-10 start only after the Must features pass testing. A short check-in every Monday compares progress with the sprint plan. |
| Assumption | Students and employers have a phone or laptop with internet access and a modern browser. | Mobile-first Bootstrap layout, with every screen tested at 360 pixels wide. |
| Risk | Free-tier limits: the Azure SQL free offer pauses when idle, and the F1 App Service plan has limited daily CPU time. | Open the app a few minutes before the demo to wake the database; move to the B1 plan using Azure for Students credit if F1 is too slow. |
| Risk | Back-end work rests on one member (Sangil). | Lardizabal is the backup back-end owner and pairs with Sangil on authentication and the database in Sprint 1\. |
| Risk | A bug in matching shows students jobs that conflict with class, which defeats the purpose of the app. | The matcher is a separate, tested class. The FR-05 test cases run in GitHub Actions on every merge, and a failing test blocks deployment. |
| Assumption | Students’ class schedules repeat weekly for the whole semester. | Students edit their schedule when it changes, and the matcher recomputes results every time the matched jobs page opens. |

## **9\. Revision history and approval**

| Version | Date | Description of change | Author |
| :---- | :---- | :---- | :---- |
| 1.0 | 10/29/2026 | Initial proposal | Lardizabal, Farhana Hazel Lobarbio, Judh Bryce Partible, Hannah Nicole Sangil, Rehana Francine |
| 1.1 | 11/06/2026 | Reworked for a pre-December MVP: fixed feature priorities and statuses, defined the FR-05 matching algorithm and its test cases, settled the tech stack, added approved school domains and email verification with an optional personal email (FR-10), and updated the data model, timeline and risks | Lardizabal, Farhana Hazel |

**Instructor's decision**

* ☐ Approved  
* ☐ Approved with revisions: \_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_  
* ☐ Not approved

Approved by: \_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_\_  Date: \_\_\_\_\_\_\_\_\_\_\_\_
