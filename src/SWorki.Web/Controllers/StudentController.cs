using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SWorki.Web.Data;
using SWorki.Web.Models;
using SWorki.Web.Models.ViewModels;
using SWorki.Web.Services;

namespace SWorki.Web.Controllers
{
    // NFR-02: every action requires the Student role
    [Authorize(Roles = "Student")]
    public class StudentController : Controller
    {
        private static readonly int[] ValidTravelBuffers = { 0, 30, 60, 90 };
        private static readonly string[] ValidLocationPreferences = { "On-site", "Remote", "Either" };

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _db;
        private readonly MatchingService _matchingService;

        public StudentController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            ApplicationDbContext db,
            MatchingService matchingService)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _db = db;
            _matchingService = matchingService;
        }

        // FR-01-AC1
        [HttpGet]
        public IActionResult Dashboard() => View();

        // FR-04-AC5 & FR-05: load student matches dynamically on each page load
        [HttpGet]
        public async Task<IActionResult> Matches()
        {
            var profile = await GetCurrentStudentProfileAsync();
            if (profile == null)
                return RedirectToAction(nameof(Profile));

            var matches = await GetMatchesForProfileAsync(profile);
            return View(matches);
        }

        // FR-06-AC1, FR-06-AC2, FR-05-AC10: recheck the job against the current schedule, then save it as Pending
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Apply(int jobId, List<int>? shiftIds)
        {
            var profile = await GetCurrentStudentProfileAsync();
            if (profile == null)
                return RedirectToAction(nameof(Profile));

            var (student, jobs) = await LoadMatchingInputAsync(profile);
            var job = jobs.FirstOrDefault(j => j.JobId == jobId);
            if (job == null)
                return RefuseApply("This job is closed or has no openings left.");

            var check = _matchingService.EvaluateForApply(student, job);
            if (!check.CanApply || check.Match == null)
                return RefuseApply($"You can no longer apply to this job: {check.Reason}");

            var chosen = new List<MatchingShiftItem>();
            if (string.Equals(job.ScheduleType, "Flexible", StringComparison.OrdinalIgnoreCase))
            {
                var ids = (shiftIds ?? []).Distinct().ToList();
                chosen = job.Shifts.Where(s => ids.Contains(s.ShiftId)).ToList();
                // Same minimum as the matcher's Flexible rule (MatchingService treats Min_Shifts 0 as 1)
                var minShifts = Math.Max(1, job.MinShifts);

                if (chosen.Count != ids.Count)
                    return RefuseApply("Pick shifts from this job only.");
                if (chosen.Count < minShifts)
                    return RefuseApply($"Pick at least {minShifts} shift(s).");
                if (chosen.Any(s => !check.Match.FittingShiftIds.Contains(s.ShiftId)))
                    return RefuseApply("One of the shifts you picked no longer fits your schedule.");
                if (student.AlreadyHiredHoursPerWeek + chosen.Sum(s => s.DurationHours) > student.MaxHoursPerWeek)
                    return RefuseApply("The shifts you picked put you over your weekly hour limit.");
            }

            var now = DateTime.UtcNow;
            var application = new JobApplication
            {
                Job_ID = job.JobId,
                Student_ID = profile.StudentId,
                Status = ApplicationStatus.Pending,
                Applied_At = now,
                Updated_At = now
            };
            _db.JobApplications.Add(application);
            // One SaveChanges so the application and its chosen shifts are stored together
            _db.ApplicationShifts.AddRange(chosen.Select(s => new ApplicationShift
            {
                JobApplication = application,
                Shift_ID = s.ShiftId
            }));
            await _db.SaveChangesAsync();

            TempData["ApplySuccess"] = $"Applied to {job.Title}.";
            return RedirectToAction(nameof(Applications));
        }

        // FR-06-AC6: the student's tracker, read fresh on every open or refresh
        [HttpGet]
        public async Task<IActionResult> Applications()
        {
            var profile = await GetCurrentStudentProfileAsync();
            if (profile == null)
                return RedirectToAction(nameof(Profile));

            var items = await _db.JobApplications
                .AsNoTracking()
                .Where(a => a.Student_ID == profile.StudentId)
                .OrderByDescending(a => a.Updated_At)
                .Select(a => new StudentApplicationItem
                {
                    ApplicationId = a.Application_ID,
                    JobId = a.Job_ID,
                    JobTitle = a.JobListing.Title,
                    CompanyName = a.JobListing.EmployerProfile.Company_Name,
                    Status = a.Status,
                    AppliedAt = a.Applied_At,
                    UpdatedAt = a.Updated_At
                })
                .ToListAsync();

            return View(items);
        }

        // FR-06-AC4, FR-06-AC5, NFR-02: only the applicant can withdraw, and only while Pending
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Withdraw(int id)
        {
            var profile = await GetCurrentStudentProfileAsync();
            if (profile == null)
                return RedirectToAction(nameof(Profile));

            var application = await _db.JobApplications.FirstOrDefaultAsync(a => a.Application_ID == id);
            if (application == null || application.Student_ID != profile.StudentId)
                return NotFound();

            if (!ApplicationStatus.StudentCanWithdraw(application.Status))
            {
                TempData["ApplicationError"] = $"A {application.Status} application cannot be withdrawn.";
                return RedirectToAction(nameof(Applications));
            }

            application.Status = ApplicationStatus.Withdrawn;
            application.Updated_At = DateTime.UtcNow;
            await _db.SaveChangesAsync();
            return RedirectToAction(nameof(Applications));
        }

        private IActionResult RefuseApply(string message)
        {
            TempData["ApplyError"] = message;
            return RedirectToAction(nameof(Matches));
        }

        // FR-02-AC2
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var userId = _userManager.GetUserId(User)!;
            var model = new StudentProfileViewModel();
            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile != null)
            {
                model.StudentIdNumber = profile.Student_ID_Number;
                model.College = profile.College;
                model.YearLevel = profile.Year_Level;
                model.SkillIds = await _db.StudentSkills
                    .Where(s => s.Student_ID == profile.StudentId)
                    .Select(s => s.Skill_ID)
                    .ToListAsync();
            }
            model.AvailableSkills = await LoadSkillsAsync();
            return View(model);
        }

        // FR-02-AC2
        [HttpPost]
        public async Task<IActionResult> Profile(StudentProfileViewModel model)
        {
            model.SkillIds = model.SkillIds.Distinct().ToList();
            var knownCount = await _db.SkillTags.CountAsync(t => model.SkillIds.Contains(t.Skill_ID));
            if (knownCount != model.SkillIds.Count)
                ModelState.AddModelError(nameof(model.SkillIds), "Choose skill tags from the list.");

            if (!ModelState.IsValid)
            {
                model.AvailableSkills = await LoadSkillsAsync();
                return View(model);
            }

            var userId = _userManager.GetUserId(User)!;
            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile == null)
            {
                profile = new StudentProfile { UserId = userId };
                _db.StudentProfiles.Add(profile);
            }
            profile.Student_ID_Number = model.StudentIdNumber;
            profile.College = model.College;
            profile.Year_Level = model.YearLevel;
            await _db.SaveChangesAsync();

            _db.StudentSkills.RemoveRange(await _db.StudentSkills.Where(s => s.Student_ID == profile.StudentId).ToListAsync());
            _db.StudentSkills.AddRange(model.SkillIds.Select(id => new StudentSkill { Student_ID = profile.StudentId, Skill_ID = id }));
            await _db.SaveChangesAsync();

            return Redirect("/Schedule");
        }

        // FR-03 & FE-S1-02: weekly schedule + work preferences screen
        [HttpGet("/Schedule")]
        public async Task<IActionResult> Schedule()
        {
            var userId = _userManager.GetUserId(User)!;
            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile == null)
                return RedirectToAction(nameof(Profile));

            var blocks = await _db.ClassBlocks
                .Where(c => c.Student_ID == profile.StudentId)
                .OrderBy(c => c.Day_Of_Week)
                .ThenBy(c => c.Start_Time)
                .ToListAsync();

            ViewBag.ClassBlocks = blocks;
            ViewBag.EarliestWorkTime = profile.Earliest_Work_Time;
            ViewBag.LatestWorkTime = profile.Latest_Work_Time;
            ViewBag.TravelBufferMinutes = profile.Travel_Buffer_Minutes;
            ViewBag.MaxHoursPerWeek = profile.Max_Hours_Per_Week;
            ViewBag.LocationPreference = profile.Location_Preference;

            return View();
        }

        // FR-03-AC1 & FR-03-AC2: add class block
        [HttpPost("/Schedule/AddClassBlock")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddClassBlock(ClassBlockInputModel input)
        {
            if (!ModelState.IsValid)
            {
                TempData["ScheduleError"] = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)) ?? "Invalid class block input.";
                return RedirectToAction(nameof(Schedule));
            }

            var userId = _userManager.GetUserId(User)!;
            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile == null)
                return RedirectToAction(nameof(Profile));

            var existingBlocks = await _db.ClassBlocks
                .Where(c => c.Student_ID == profile.StudentId)
                .ToListAsync();

            var error = ClassBlockValidator.Validate(input, existingBlocks);
            if (error != null)
            {
                TempData["ScheduleError"] = error;
                return RedirectToAction(nameof(Schedule));
            }

            var block = new ClassBlock
            {
                Student_ID = profile.StudentId,
                Course_Code = input.CourseCode.Trim(),
                Day_Of_Week = ClassBlockValidator.NormalizeDay(input.DayOfWeek)!,
                Start_Time = input.StartTime,
                End_Time = input.EndTime
            };

            _db.ClassBlocks.Add(block);
            await _db.SaveChangesAsync();

            TempData["ScheduleSuccess"] = "Class block saved.";
            return RedirectToAction(nameof(Schedule));
        }

        // FR-03-AC1, FR-03-AC2 & NFR-02: edit only own class block
        [HttpPost("/Schedule/EditClassBlock")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> EditClassBlock(ClassBlockInputModel input)
        {
            if (!ModelState.IsValid)
            {
                TempData["ScheduleError"] = ModelState.Values
                    .SelectMany(v => v.Errors)
                    .Select(e => e.ErrorMessage)
                    .FirstOrDefault(m => !string.IsNullOrWhiteSpace(m)) ?? "Invalid class block input.";
                return RedirectToAction(nameof(Schedule));
            }

            if (!input.BlockId.HasValue)
                return BadRequest();

            var userId = _userManager.GetUserId(User)!;
            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile == null)
                return RedirectToAction(nameof(Profile));

            var block = await _db.ClassBlocks.FirstOrDefaultAsync(c => c.Block_ID == input.BlockId.Value);
            if (block == null)
                return NotFound();

            // NFR-02: student can edit only their own class block
            if (block.Student_ID != profile.StudentId)
                return Forbid();

            var existingBlocks = await _db.ClassBlocks
                .Where(c => c.Student_ID == profile.StudentId)
                .ToListAsync();

            var error = ClassBlockValidator.Validate(input, existingBlocks, block.Block_ID);
            if (error != null)
            {
                TempData["ScheduleError"] = error;
                return RedirectToAction(nameof(Schedule));
            }

            block.Course_Code = input.CourseCode.Trim();
            block.Day_Of_Week = ClassBlockValidator.NormalizeDay(input.DayOfWeek)!;
            block.Start_Time = input.StartTime;
            block.End_Time = input.EndTime;

            await _db.SaveChangesAsync();

            TempData["ScheduleSuccess"] = "Class block updated.";
            return RedirectToAction(nameof(Schedule));
        }

        // FR-03 & NFR-02: delete only own class block
        [HttpPost("/Schedule/DeleteClassBlock/{id:int}")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteClassBlock(int id)
        {
            var userId = _userManager.GetUserId(User)!;
            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile == null)
                return RedirectToAction(nameof(Profile));

            var block = await _db.ClassBlocks.FirstOrDefaultAsync(c => c.Block_ID == id);
            if (block == null)
                return NotFound();

            // NFR-02: student can delete only their own class block
            if (block.Student_ID != profile.StudentId)
                return Forbid();

            _db.ClassBlocks.Remove(block);
            await _db.SaveChangesAsync();

            TempData["ScheduleSuccess"] = "Class block deleted.";
            return RedirectToAction(nameof(Schedule));
        }

        // FR-03-AC3: save work preferences
        [HttpPost("/Schedule/SavePreferences")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SavePreferences(
            TimeSpan earliestWorkTime,
            TimeSpan latestWorkTime,
            int travelBufferMinutes,
            int maxHoursPerWeek,
            string locationPreference)
        {
            var userId = _userManager.GetUserId(User)!;
            var profile = await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile == null)
                return RedirectToAction(nameof(Profile));

            if (!ValidTravelBuffers.Contains(travelBufferMinutes))
            {
                TempData["ScheduleError"] = "Travel buffer must be 0, 30, 60, or 90 minutes.";
                return RedirectToAction(nameof(Schedule));
            }

            if (latestWorkTime <= earliestWorkTime)
            {
                TempData["ScheduleError"] = "Latest work time must be after earliest work time.";
                return RedirectToAction(nameof(Schedule));
            }

            if (maxHoursPerWeek <= 0 || maxHoursPerWeek > 168)
            {
                TempData["ScheduleError"] = "Maximum weekly work hours must be between 1 and 168.";
                return RedirectToAction(nameof(Schedule));
            }

            if (!ValidLocationPreferences.Contains(locationPreference))
            {
                TempData["ScheduleError"] = "Location preference must be On-site, Remote, or Either.";
                return RedirectToAction(nameof(Schedule));
            }

            profile.Earliest_Work_Time = earliestWorkTime;
            profile.Latest_Work_Time = latestWorkTime;
            profile.Travel_Buffer_Minutes = travelBufferMinutes;
            profile.Max_Hours_Per_Week = maxHoursPerWeek;
            profile.Location_Preference = locationPreference;

            await _db.SaveChangesAsync();

            TempData["ScheduleSuccess"] = "Work preferences saved.";
            return RedirectToAction(nameof(Schedule));
        }

        private const string AccountDeletionWarning =
            "Deleting your account permanently removes your profile, schedule and all your job applications. Employers you applied to will no longer see your applications. This cannot be undone.";

        // NFR-05 (RA 10173) & NFR-02: confirmed student account and data deletion
        [HttpGet]
        public async Task<IActionResult> DeleteAccount()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            ViewData["DeletionWarning"] = AccountDeletionWarning;
            return View();
        }

        [HttpPost, ActionName("DeleteAccount")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteAccountConfirmed()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return Challenge();
            }

            ViewData["DeletionWarning"] = AccountDeletionWarning;

            var strategy = _db.Database.CreateExecutionStrategy();
            IdentityResult? deleteResult = null;

            await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _db.Database.BeginTransactionAsync();

                // Clear tracked entries so ExecuteDeleteAsync does not conflict with tracked entities.
                _db.ChangeTracker.Clear();

                var profile = await _db.StudentProfiles
                    .AsNoTracking()
                    .FirstOrDefaultAsync(p => p.UserId == user.Id);

                if (profile != null)
                {
                    var applicationIds = await _db.JobApplications
                        .Where(a => a.Student_ID == profile.StudentId)
                        .Select(a => a.Application_ID)
                        .ToListAsync();

                    if (applicationIds.Count > 0)
                    {
                        await _db.ApplicationShifts
                            .Where(s => applicationIds.Contains(s.Application_ID))
                            .ExecuteDeleteAsync();

                        await _db.JobApplications
                            .Where(a => a.Student_ID == profile.StudentId)
                            .ExecuteDeleteAsync();
                    }

                    await _db.StudentSkills
                        .Where(s => s.Student_ID == profile.StudentId)
                        .ExecuteDeleteAsync();

                    await _db.ClassBlocks
                        .Where(c => c.Student_ID == profile.StudentId)
                        .ExecuteDeleteAsync();

                    await _db.StudentProfiles
                        .Where(p => p.StudentId == profile.StudentId)
                        .ExecuteDeleteAsync();
                }

                // Delete the Identity user inside the same transaction before committing.
                var trackedUser = await _userManager.FindByIdAsync(user.Id);
                if (trackedUser != null)
                {
                    deleteResult = await _userManager.DeleteAsync(trackedUser);
                    if (!deleteResult.Succeeded)
                    {
                        await transaction.RollbackAsync();
                        return;
                    }
                }

                await transaction.CommitAsync();
            });

            if (deleteResult != null && !deleteResult.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Unable to delete your account. Please try again.");
                return View("DeleteAccount");
            }

            // Sign out only after the deletion transaction is committed.
            await _signInManager.SignOutAsync();

            return RedirectToAction("Login", "Account");
        }

        internal async Task<List<MatchedJobItem>> GetMatchesForProfileAsync(StudentProfile profile)
        {
            var (student, jobs) = await LoadMatchingInputAsync(profile);
            return _matchingService.RankMatches(student, jobs).ToList();
        }

        // FR-05 inputs from the student's current schedule; shared by the matched list and the Apply recheck (FR-06-AC1)
        private async Task<(MatchingStudentContext Student, List<MatchingJobCandidate> Jobs)> LoadMatchingInputAsync(StudentProfile profile)
        {
            var classBlocks = await _db.ClassBlocks
                .AsNoTracking()
                .Where(c => c.Student_ID == profile.StudentId)
                .ToListAsync();

            var skillIds = await _db.StudentSkills
                .AsNoTracking()
                .Where(s => s.Student_ID == profile.StudentId)
                .Select(s => s.Skill_ID)
                .ToListAsync();

            var studentApplications = await _db.JobApplications
                .AsNoTracking()
                .Where(a => a.Student_ID == profile.StudentId)
                .Select(a => new { a.Application_ID, a.Job_ID, a.Status })
                .ToListAsync();

            var appliedJobIds = studentApplications
                .Select(a => a.Job_ID)
                .Distinct()
                .ToList();

            var hiredApplications = studentApplications
                .Where(a => string.Equals(a.Status, "Hired", StringComparison.OrdinalIgnoreCase))
                .ToList();

            var hiredJobIds = hiredApplications.Select(a => a.Job_ID).Distinct().ToList();
            var hiredAppIds = hiredApplications.Select(a => a.Application_ID).Distinct().ToList();

            var hiredJobs = hiredJobIds.Count > 0
                ? await _db.JobListings
                    .AsNoTracking()
                    .Where(j => hiredJobIds.Contains(j.Job_ID))
                    .Select(j => new { j.Job_ID, j.Schedule_Type })
                    .ToListAsync()
                : [];

            var hiredShifts = hiredJobIds.Count > 0
                ? await _db.JobShifts
                    .AsNoTracking()
                    .Where(s => hiredJobIds.Contains(s.Job_ID))
                    .ToListAsync()
                : [];

            var hiredApplicationShiftIds = hiredAppIds.Count > 0
                ? await _db.ApplicationShifts
                    .AsNoTracking()
                    .Where(ash => hiredAppIds.Contains(ash.Application_ID))
                    .Select(ash => new { ash.Application_ID, ash.Shift_ID })
                    .ToListAsync()
                : [];

            var shiftHoursById = hiredShifts.ToDictionary(
                s => s.Shift_ID,
                s => Math.Max(0.0, (s.End_Time - s.Start_Time).TotalHours));

            var shiftsByHiredJobId = hiredShifts
                .GroupBy(s => s.Job_ID)
                .ToDictionary(g => g.Key, g => g.Sum(s => Math.Max(0.0, (s.End_Time - s.Start_Time).TotalHours)));

            var appShiftIdsByAppId = hiredApplicationShiftIds
                .GroupBy(x => x.Application_ID)
                .ToDictionary(g => g.Key, g => g.Select(x => x.Shift_ID).ToList());

            var hiredJobScheduleById = hiredJobs.ToDictionary(j => j.Job_ID, j => j.Schedule_Type);

            double alreadyHiredHours = 0.0;
            foreach (var hiredApp in hiredApplications)
            {
                if (!hiredJobScheduleById.TryGetValue(hiredApp.Job_ID, out var scheduleType))
                    continue;

                if (string.Equals(scheduleType, "Flexible", StringComparison.OrdinalIgnoreCase))
                {
                    if (appShiftIdsByAppId.TryGetValue(hiredApp.Application_ID, out var chosenIds))
                    {
                        alreadyHiredHours += chosenIds.Sum(id => shiftHoursById.TryGetValue(id, out var h) ? h : 0.0);
                    }
                }
                else
                {
                    if (shiftsByHiredJobId.TryGetValue(hiredApp.Job_ID, out var jobHours))
                    {
                        alreadyHiredHours += jobHours;
                    }
                }
            }

            var studentContext = new MatchingStudentContext
            {
                StudentId = profile.StudentId,
                EarliestWorkTime = profile.Earliest_Work_Time,
                LatestWorkTime = profile.Latest_Work_Time,
                TravelBufferMinutes = profile.Travel_Buffer_Minutes,
                MaxHoursPerWeek = profile.Max_Hours_Per_Week,
                LocationPreference = profile.Location_Preference,
                SkillIds = skillIds,
                ClassBlocks = classBlocks.Select(c => new MatchingClassBlock
                {
                    DayOfWeek = c.Day_Of_Week,
                    StartTime = c.Start_Time,
                    EndTime = c.End_Time
                }).ToList(),
                AppliedJobIds = appliedJobIds,
                AlreadyHiredHoursPerWeek = alreadyHiredHours
            };

            var activeJobs = await _db.JobListings
                .AsNoTracking()
                .Where(j => j.Status == "Active")
                .ToListAsync();

            if (activeJobs.Count == 0)
                return (studentContext, []);

            var activeJobIds = activeJobs.Select(j => j.Job_ID).ToList();

            var hiredCountsByJobId = await _db.JobApplications
                .AsNoTracking()
                .Where(a => activeJobIds.Contains(a.Job_ID) && a.Status == "Hired")
                .GroupBy(a => a.Job_ID)
                .Select(g => new { JobId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.JobId, x => x.Count);

            var allShifts = await _db.JobShifts
                .AsNoTracking()
                .Where(s => activeJobIds.Contains(s.Job_ID))
                .ToListAsync();

            var allSkills = await _db.JobSkills
                .AsNoTracking()
                .Where(js => activeJobIds.Contains(js.Job_ID))
                .ToListAsync();

            var shiftsByJob = allShifts.GroupBy(s => s.Job_ID).ToDictionary(g => g.Key, g => g.ToList());
            var skillsByJob = allSkills.GroupBy(s => s.Job_ID).ToDictionary(g => g.Key, g => g.Select(x => x.Skill_ID).ToList());

            var candidates = new List<MatchingJobCandidate>(activeJobs.Count);
            foreach (var j in activeJobs)
            {
                var hiredCount = hiredCountsByJobId.TryGetValue(j.Job_ID, out var hc) ? hc : 0;
                var openingsLeft = j.Openings - hiredCount;
                if (openingsLeft <= 0)
                    continue;

                candidates.Add(new MatchingJobCandidate
                {
                    JobId = j.Job_ID,
                    EmployerId = j.Employer_ID,
                    Title = j.Title,
                    Description = j.Description,
                    HourlyRate = j.Hourly_Rate,
                    WorkMode = j.Work_Mode,
                    Address = j.Address,
                    Openings = openingsLeft,
                    ScheduleType = j.Schedule_Type,
                    MinShifts = j.Min_Shifts,
                    Status = j.Status,
                    CreatedAt = j.Created_At,
                    Shifts = shiftsByJob.TryGetValue(j.Job_ID, out var js)
                        ? js.Select(s => new MatchingShiftItem
                        {
                            ShiftId = s.Shift_ID,
                            DayOfWeek = s.Day_Of_Week,
                            StartTime = s.Start_Time,
                            EndTime = s.End_Time
                        }).ToList()
                        : [],
                    RequiredSkillIds = skillsByJob.TryGetValue(j.Job_ID, out var sk) ? sk : []
                });
            }

            return (studentContext, candidates);
        }

        private async Task<StudentProfile?> GetCurrentStudentProfileAsync()
        {
            var userId = _userManager.GetUserId(User);
            if (string.IsNullOrEmpty(userId))
                return null;

            return await _db.StudentProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
        }

        // The skill tag list is seeded by DbInitializer.
        private Task<List<SkillTags>> LoadSkillsAsync() =>
            _db.SkillTags.OrderBy(t => t.Name).ToListAsync();
    }
}