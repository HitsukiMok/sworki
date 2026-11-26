using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SWorki.Web.Data;
using SWorki.Web.Models;
using SWorki.Web.Models.ViewModels;

namespace SWorki.Web.Controllers
{
    // NFR-02: every action requires the Employer role
    [Authorize(Roles = "Employer")]
    public class EmployerController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _db;

        public EmployerController(UserManager<ApplicationUser> userManager, ApplicationDbContext db)
        {
            _userManager = userManager;
            _db = db;
        }

        // FR-01-AC2
        [HttpGet]
        public IActionResult Dashboard() => View();

        // FR-02-AC3
        [HttpGet]
        public async Task<IActionResult> Profile()
        {
            var userId = _userManager.GetUserId(User)!;
            var profile = await _db.EmployerProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            var model = profile == null ? new EmployerProfileViewModel() : new EmployerProfileViewModel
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
        public async Task<IActionResult> Profile(EmployerProfileViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var userId = _userManager.GetUserId(User)!;
            var profile = await _db.EmployerProfiles.FirstOrDefaultAsync(p => p.UserId == userId);
            if (profile == null)
            {
                profile = new EmployerProfile { UserId = userId };
                _db.EmployerProfiles.Add(profile);
            }
            profile.Company_Name = model.CompanyName;
            profile.Business_Type = model.BusinessType;
            profile.Contact_Number = model.ContactNumber;
            profile.Business_Address = model.BusinessAddress;
            await _db.SaveChangesAsync();

            return Redirect("/Employer/Dashboard");
        }
    }
}
