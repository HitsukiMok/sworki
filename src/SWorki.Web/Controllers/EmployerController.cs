using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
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
    // NFR-02: every action requires the Employer role
    [Authorize(Roles = "Employer")]
    public class EmployerController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser>? _userManager;

        public EmployerController(ApplicationDbContext context)
        {
            _context = context;
        }

        [ActivatorUtilitiesConstructor]
        public EmployerController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // FR-01-AC2
        [HttpGet]
        public IActionResult Dashboard() => View();

        // FR-02-AC3
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Challenge();
            }

            var profile = await _context.EmployerProfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(p => p.UserId == userId);

            var model = profile == null
                ? new EmployerProfileViewModel()
                : new EmployerProfileViewModel
                {
                    CompanyName = profile.Company_Name,
                    BusinessType = profile.Business_Type,
                    ContactNumber = profile.Contact_Number,
                    BusinessAddress = profile.Business_Address
                };

            return View(model);
        }

        // FR-02-AC3
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Profile(EmployerProfileViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var userId = GetCurrentUserId();
            if (string.IsNullOrWhiteSpace(userId))
            {
                return Challenge();
            }

            var profile = await _context.EmployerProfiles
                .FirstOrDefaultAsync(p => p.UserId == userId);

            if (profile == null)
            {
                profile = new EmployerProfile { UserId = userId };
                _context.EmployerProfiles.Add(profile);
            }

            profile.Company_Name = model.CompanyName;
            profile.Business_Type = model.BusinessType;
            profile.Contact_Number = model.ContactNumber;
            profile.Business_Address = model.BusinessAddress;
            await _context.SaveChangesAsync();

            return Redirect("/Employer/Dashboard");
        }

        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var employer = await GetCurrentEmployerProfileAsync();
            if (employer is null)
            {
                return Forbid();
            }

            var jobs = await _context.JobListings
                .AsNoTracking()
                .Where(j => j.Employer_ID == employer.Employer_ID)
                .OrderByDescending(j => j.Created_At)
                .Select(j => new EmployerJobSummaryItem
                {
                    JobId = j.Job_ID,
                    Title = j.Title,
                    WorkMode = j.Work_Mode,
                    ScheduleType = j.Schedule_Type,
                    Status = j.Status,
                    HourlyRate = j.Hourly_Rate,
                    Openings = j.Openings,
                    ApplicantCount = _context.JobApplications.Count(a => a.Job_ID == j.Job_ID)
                })
                .ToListAsync();

            return View(jobs);
        }

        [HttpGet]
        public IActionResult Create()
        {
            return View(new JobPostingInputModel
            {
                WorkMode = "On-site",
                ScheduleType = "Fixed",
                Openings = 1,
                MinShifts = 1,
                Shifts = [new JobShiftInputModel()]
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(JobPostingInputModel model)
        {
            var employer = await GetCurrentEmployerProfileAsync();
            if (employer is null)
            {
                return Forbid();
            }

            var validationError = JobPostingValidator.Validate(model);
            if (!ModelState.IsValid || validationError is not null)
            {
                if (validationError is not null)
                {
                    ModelState.AddModelError(string.Empty, validationError);
                }

                return View(model);
            }

            var normalizedMode = JobPostingValidator.NormalizeWorkMode(model.WorkMode)!;
            var normalizedSchedule = JobPostingValidator.NormalizeScheduleType(model.ScheduleType)!;

            var job = new JobListing
            {
                Employer_ID = employer.Employer_ID,
                Title = model.Title.Trim(),
                Description = (model.Description ?? string.Empty).Trim(),
                Hourly_Rate = model.HourlyRate,
                Work_Mode = normalizedMode,
                Address = normalizedMode == "Remote"
                    ? (model.Address ?? string.Empty).Trim()
                    : model.Address!.Trim(),
                Openings = model.Openings,
                Schedule_Type = normalizedSchedule,
                Min_Shifts = normalizedSchedule == "Flexible"
                    ? model.MinShifts
                    : model.Shifts.Count,
                Status = "Active",
                Created_At = DateTime.UtcNow
            };

            _context.JobListings.Add(job);

            foreach (var s in model.Shifts)
            {
                _context.JobShifts.Add(new JobShift
                {
                    JobListing = job,
                    Day_Of_Week = JobPostingValidator.NormalizeDay(s.DayOfWeek)!,
                    Start_Time = s.StartTime,
                    End_Time = s.EndTime
                });
            }

            var distinctSkillIds = model.SkillTagIds.Distinct().ToList();
            if (distinctSkillIds.Count > 0)
            {
                var validSkillIds = await _context.SkillTags
                    .Where(st => distinctSkillIds.Contains(st.Skill_ID))
                    .Select(st => st.Skill_ID)
                    .ToListAsync();

                foreach (var skillId in validSkillIds)
                {
                    _context.JobSkills.Add(new JobSkill
                    {
                        JobListing = job,
                        Skill_ID = skillId
                    });
                }
            }

            // Single SaveChangesAsync so JobListing, JobShifts, and JobSkills persist atomically
            await _context.SaveChangesAsync();

            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id)
        {
            var employer = await GetCurrentEmployerProfileAsync();
            if (employer is null)
            {
                return Forbid();
            }

            var job = await _context.JobListings
                .FirstOrDefaultAsync(j => j.Job_ID == id);

            if (job is null)
            {
                return NotFound();
            }

            if (job.Employer_ID != employer.Employer_ID)
            {
                return Forbid();
            }

            var shifts = await _context.JobShifts
                .AsNoTracking()
                .Where(s => s.Job_ID == job.Job_ID)
                .OrderBy(s => s.Shift_ID)
                .Select(s => new JobShiftInputModel
                {
                    ShiftId = s.Shift_ID,
                    DayOfWeek = s.Day_Of_Week,
                    StartTime = s.Start_Time,
                    EndTime = s.End_Time
                })
                .ToListAsync();

            var skillIds = await _context.JobSkills
                .AsNoTracking()
                .Where(js => js.Job_ID == job.Job_ID)
                .Select(js => js.Skill_ID)
                .ToListAsync();

            return View(new JobPostingInputModel
            {
                JobId = job.Job_ID,
                Title = job.Title,
                Description = job.Description,
                HourlyRate = job.Hourly_Rate,
                WorkMode = job.Work_Mode,
                Address = job.Address,
                Openings = job.Openings,
                ScheduleType = job.Schedule_Type,
                MinShifts = job.Min_Shifts,
                Shifts = shifts,
                SkillTagIds = skillIds
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, JobPostingInputModel model)
        {
            var employer = await GetCurrentEmployerProfileAsync();
            if (employer is null)
            {
                return Forbid();
            }

            var job = await _context.JobListings
                .FirstOrDefaultAsync(j => j.Job_ID == id);

            if (job is null)
            {
                return NotFound();
            }

            if (job.Employer_ID != employer.Employer_ID)
            {
                return Forbid();
            }

            model.JobId = id;
            var validationError = JobPostingValidator.Validate(model);
            if (!ModelState.IsValid || validationError is not null)
            {
                if (validationError is not null)
                {
                    ModelState.AddModelError(string.Empty, validationError);
                }

                return View(model);
            }

            var existingShifts = await _context.JobShifts
                .Where(s => s.Job_ID == job.Job_ID)
                .ToListAsync();

            var keptShiftIds = model.Shifts
                .Where(s => s.ShiftId.HasValue)
                .Select(s => s.ShiftId!.Value)
                .ToHashSet();

            var shiftsToRemove = existingShifts
                .Where(s => !keptShiftIds.Contains(s.Shift_ID))
                .ToList();

            if (shiftsToRemove.Count > 0)
            {
                var candidateShiftIds = shiftsToRemove.Select(s => s.Shift_ID).ToList();
                var hasChosenApplicantShifts = await _context.ApplicationShifts
                    .AsNoTracking()
                    .AnyAsync(ash => candidateShiftIds.Contains(ash.Shift_ID));

                if (hasChosenApplicantShifts)
                {
                    // TODO(question): Confirm with PM / FSD how shift removal/modification should behave when an applicant has already selected a shift.
                    ModelState.AddModelError(
                        string.Empty,
                        "Cannot remove a shift that has already been selected by an applicant.");
                    return View(model);
                }

                _context.JobShifts.RemoveRange(shiftsToRemove);
            }

            var existingById = existingShifts.ToDictionary(s => s.Shift_ID);
            foreach (var shiftInput in model.Shifts)
            {
                var normalizedDay = JobPostingValidator.NormalizeDay(shiftInput.DayOfWeek)!;
                if (shiftInput.ShiftId.HasValue && existingById.TryGetValue(shiftInput.ShiftId.Value, out var existingShift))
                {
                    existingShift.Day_Of_Week = normalizedDay;
                    existingShift.Start_Time = shiftInput.StartTime;
                    existingShift.End_Time = shiftInput.EndTime;
                }
                else
                {
                    _context.JobShifts.Add(new JobShift
                    {
                        Job_ID = job.Job_ID,
                        Day_Of_Week = normalizedDay,
                        Start_Time = shiftInput.StartTime,
                        End_Time = shiftInput.EndTime
                    });
                }
            }

            var normalizedMode = JobPostingValidator.NormalizeWorkMode(model.WorkMode)!;
            var normalizedSchedule = JobPostingValidator.NormalizeScheduleType(model.ScheduleType)!;

            job.Title = model.Title.Trim();
            job.Description = (model.Description ?? string.Empty).Trim();
            job.Hourly_Rate = model.HourlyRate;
            job.Work_Mode = normalizedMode;
            job.Address = normalizedMode == "Remote"
                ? (model.Address ?? string.Empty).Trim()
                : model.Address!.Trim();
            job.Openings = model.Openings;
            job.Schedule_Type = normalizedSchedule;
            job.Min_Shifts = normalizedSchedule == "Flexible"
                ? model.MinShifts
                : model.Shifts.Count;

            var existingSkills = await _context.JobSkills
                .Where(js => js.Job_ID == job.Job_ID)
                .ToListAsync();
            _context.JobSkills.RemoveRange(existingSkills);

            var distinctSkillIds = model.SkillTagIds.Distinct().ToList();
            if (distinctSkillIds.Count > 0)
            {
                var validSkillIds = await _context.SkillTags
                    .Where(st => distinctSkillIds.Contains(st.Skill_ID))
                    .Select(st => st.Skill_ID)
                    .ToListAsync();

                foreach (var skillId in validSkillIds)
                {
                    _context.JobSkills.Add(new JobSkill
                    {
                        Job_ID = job.Job_ID,
                        Skill_ID = skillId
                    });
                }
            }

            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Close(int id)
        {
            var employer = await GetCurrentEmployerProfileAsync();
            if (employer is null)
            {
                return Forbid();
            }

            var job = await _context.JobListings
                .FirstOrDefaultAsync(j => j.Job_ID == id);

            if (job is null)
            {
                return NotFound();
            }

            if (job.Employer_ID != employer.Employer_ID)
            {
                return Forbid();
            }

            job.Status = "Closed";
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Index));
        }

        // FR-06-AC6, NFR-05: applicants of the employer's own job; a student appears here only after applying
        [HttpGet]
        public async Task<IActionResult> Applicants(int id)
        {
            var employer = await GetCurrentEmployerProfileAsync();
            if (employer is null)
            {
                return Forbid();
            }

            var job = await _context.JobListings.AsNoTracking().FirstOrDefaultAsync(j => j.Job_ID == id);
            if (job is null)
            {
                return NotFound();
            }

            if (job.Employer_ID != employer.Employer_ID)
            {
                return Forbid();
            }

            var applications = await _context.JobApplications
                .AsNoTracking()
                .Where(a => a.Job_ID == id)
                .OrderByDescending(a => a.Applied_At)
                .Select(a => new
                {
                    a.Application_ID,
                    a.Student_ID,
                    a.Status,
                    a.Applied_At,
                    a.Updated_At,
                    a.StudentProfile.User.Full_Name,
                    a.StudentProfile.College,
                    a.StudentProfile.Year_Level
                })
                .ToListAsync();

            var studentIds = applications.Select(a => a.Student_ID).ToList();
            var skillsByStudent = (await _context.StudentSkills
                    .AsNoTracking()
                    .Where(s => studentIds.Contains(s.Student_ID))
                    .Select(s => new { s.Student_ID, s.SkillTag.Name })
                    .ToListAsync())
                .ToLookup(s => s.Student_ID, s => s.Name);

            var applicationIds = applications.Select(a => a.Application_ID).ToList();
            var shiftsByApplication = (await _context.ApplicationShifts
                    .AsNoTracking()
                    .Where(s => applicationIds.Contains(s.Application_ID))
                    .Select(s => new { s.Application_ID, s.JobShift.Day_Of_Week, s.JobShift.Start_Time, s.JobShift.End_Time })
                    .ToListAsync())
                .ToLookup(s => s.Application_ID, s => $"{s.Day_Of_Week} {s.Start_Time:hh\\:mm}–{s.End_Time:hh\\:mm}");

            return View(new EmployerApplicantsViewModel
            {
                JobId = job.Job_ID,
                JobTitle = job.Title,
                Applicants = applications.Select(a => new EmployerApplicantItem
                {
                    ApplicationId = a.Application_ID,
                    StudentName = a.Full_Name,
                    College = a.College,
                    YearLevel = a.Year_Level,
                    Skills = skillsByStudent[a.Student_ID].OrderBy(n => n).ToList(),
                    ChosenShifts = shiftsByApplication[a.Application_ID].ToList(),
                    Status = a.Status,
                    AppliedAt = a.Applied_At,
                    UpdatedAt = a.Updated_At
                }).ToList()
            });
        }

        // FR-06-AC3, FR-06-AC5, NFR-02: only the hiring employer moves an application, and only along the allowed changes
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateApplicationStatus(int id, string status)
        {
            var employer = await GetCurrentEmployerProfileAsync();
            if (employer is null)
            {
                return Forbid();
            }

            var application = await _context.JobApplications
                .Include(a => a.JobListing)
                .FirstOrDefaultAsync(a => a.Application_ID == id);

            if (application is null)
            {
                return NotFound();
            }

            if (application.JobListing.Employer_ID != employer.Employer_ID)
            {
                return Forbid();
            }

            if (!ApplicationStatus.EmployerCanChange(application.Status, status))
            {
                TempData["ApplicationError"] = $"A {application.Status} application cannot be changed to {status}.";
                return RedirectToAction(nameof(Applicants), new { id = application.Job_ID });
            }

            application.Status = status;
            application.Updated_At = DateTime.UtcNow;
            await _context.SaveChangesAsync();
            return RedirectToAction(nameof(Applicants), new { id = application.Job_ID });
        }

        private string? GetCurrentUserId()
        {
            if (_userManager is not null)
            {
                var managerUserId = _userManager.GetUserId(User);
                if (!string.IsNullOrWhiteSpace(managerUserId))
                {
                    return managerUserId;
                }
            }

            return User.FindFirstValue(ClaimTypes.NameIdentifier);
        }

        private async Task<EmployerProfile?> GetCurrentEmployerProfileAsync()
        {
            var userId = GetCurrentUserId();
            if (string.IsNullOrWhiteSpace(userId))
            {
                return null;
            }

            return await _context.EmployerProfiles
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.UserId == userId);
        }
    }

    public sealed class EmployerJobSummaryItem
    {
        public int JobId { get; set; }
        public string Title { get; set; } = string.Empty;
        public string WorkMode { get; set; } = string.Empty;
        public string ScheduleType { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal HourlyRate { get; set; }
        public int Openings { get; set; }
        public int ApplicantCount { get; set; }
    }

    public sealed class JobPostingInputModel
    {
        public int? JobId { get; set; }

        [Required]
        [StringLength(150)]
        public string Title { get; set; } = string.Empty;

        [StringLength(2000)]
        public string? Description { get; set; }

        [Range(typeof(decimal), "0.01", "79228162514264337593543950335", ErrorMessage = "Hourly rate must be greater than ₱0.")]
        public decimal HourlyRate { get; set; }

        [Required]
        public string WorkMode { get; set; } = "On-site";

        [StringLength(300)]
        public string? Address { get; set; }

        [Range(1, 1000)]
        public int Openings { get; set; } = 1;

        [Required]
        public string ScheduleType { get; set; } = "Fixed";

        public int MinShifts { get; set; } = 1;

        public List<JobShiftInputModel> Shifts { get; set; } = [];

        public List<int> SkillTagIds { get; set; } = [];
    }

    public sealed class JobShiftInputModel
    {
        public int? ShiftId { get; set; }

        [Required]
        public string DayOfWeek { get; set; } = "Monday";

        [Required]
        public TimeSpan StartTime { get; set; }

        [Required]
        public TimeSpan EndTime { get; set; }
    }

    public static class JobPostingValidator
    {
        private static readonly string[] ValidDays =
        [
            "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday"
        ];

        public static string? NormalizeWorkMode(string? workMode)
        {
            if (string.IsNullOrWhiteSpace(workMode))
            {
                return null;
            }

            return workMode.Trim().ToLowerInvariant() switch
            {
                "on-site" or "onsite" => "On-site",
                "remote" => "Remote",
                _ => null
            };
        }

        public static string? NormalizeScheduleType(string? scheduleType)
        {
            if (string.IsNullOrWhiteSpace(scheduleType))
            {
                return null;
            }

            return scheduleType.Trim().ToLowerInvariant() switch
            {
                "fixed" => "Fixed",
                "flexible" => "Flexible",
                _ => null
            };
        }

        public static string? NormalizeDay(string? day)
        {
            if (string.IsNullOrWhiteSpace(day))
            {
                return null;
            }

            var trimmed = day.Trim();
            foreach (var valid in ValidDays)
            {
                if (string.Equals(valid, trimmed, StringComparison.OrdinalIgnoreCase))
                {
                    return valid;
                }
            }

            return null;
        }

        public static string? Validate(JobPostingInputModel model)
        {
            if (string.IsNullOrWhiteSpace(model.Title))
            {
                return "Title is required.";
            }

            if (model.HourlyRate <= 0m)
            {
                return "Hourly rate must be above ₱0.";
            }

            if (model.Openings < 1)
            {
                return "Openings must be at least 1.";
            }

            var normalizedMode = NormalizeWorkMode(model.WorkMode);
            if (normalizedMode is null)
            {
                return "Work mode must be On-site or Remote.";
            }

            if (normalizedMode == "On-site" && string.IsNullOrWhiteSpace(model.Address))
            {
                return "Address is required for On-site jobs.";
            }

            var normalizedSchedule = NormalizeScheduleType(model.ScheduleType);
            if (normalizedSchedule is null)
            {
                return "Schedule type must be Fixed or Flexible.";
            }

            if (model.Shifts is null || model.Shifts.Count == 0)
            {
                return "At least one shift is required.";
            }

            if (normalizedSchedule == "Flexible" && model.MinShifts < 0)
            {
                return "Minimum shifts cannot be negative.";
            }

            var normalizedShifts = new List<(string Day, TimeSpan Start, TimeSpan End)>(model.Shifts.Count);
            foreach (var shift in model.Shifts)
            {
                var day = NormalizeDay(shift.DayOfWeek);
                if (day is null)
                {
                    return $"Invalid shift day '{shift.DayOfWeek}'.";
                }

                if (shift.EndTime <= shift.StartTime)
                {
                    return "Each shift must start before it ends on the same day.";
                }

                normalizedShifts.Add((day, shift.StartTime, shift.EndTime));
            }

            for (var i = 0; i < normalizedShifts.Count; i++)
            {
                for (var j = i + 1; j < normalizedShifts.Count; j++)
                {
                    var a = normalizedShifts[i];
                    var b = normalizedShifts[j];
                    if (a.Day == b.Day && a.Start < b.End && b.Start < a.End)
                    {
                        return "Shifts on the same day must not overlap.";
                    }
                }
            }

            return null;
        }
    }
}