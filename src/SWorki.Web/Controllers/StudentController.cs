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
        private readonly ApplicationDbContext _db;

        public StudentController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        // FR-01-AC1
        [HttpGet]
        public IActionResult Dashboard() => View();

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
            await _db.SaveChangesAsync(); // assigns StudentId for a new profile

            // Replace the student's skill tags with the posted ones.
            _db.StudentSkills.RemoveRange(await _db.StudentSkills.Where(s => s.Student_ID == profile.StudentId).ToListAsync());
            _db.StudentSkills.AddRange(model.SkillIds.Select(id => new StudentSkill { Student_ID = profile.StudentId, Skill_ID = id }));
            await _db.SaveChangesAsync();

            // FR-02-AC2: the student goes to the schedule screen first; that screen is built in BE-S1-03 (#5).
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

        // The skill tag list is seeded by DbInitializer.
        private Task<List<SkillTags>> LoadSkillsAsync() =>
            _db.SkillTags.OrderBy(t => t.Name).ToListAsync();
    }
}