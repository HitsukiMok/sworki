using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SWorki.Web.Data;
using SWorki.Web.Models;
using SWorki.Web.Models.ViewModels;

namespace SWorki.Web.Controllers
{
    // NFR-02: every action requires the Student role
    [Authorize(Roles = "Student")]
    public class StudentController : Controller
    {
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

        // The skill tag list is seeded by DbInitializer.
        private Task<List<SkillTags>> LoadSkillsAsync() =>
            _db.SkillTags.OrderBy(t => t.Name).ToListAsync();
    }
}
