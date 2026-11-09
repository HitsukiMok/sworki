using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using SWorki.Web.Data;
using SWorki.Web.Models;
using SWorki.Web.Models.ViewModels;

namespace SWorki.Web.Controllers
{
    // FR-01 sign-up and login, FR-02-AC1 role choice, NFR-05 consent.
    // NFR-02: [AllowAnonymous] is per action so it does not override [Authorize] on Logout.
    public class AccountController : Controller
    {
        private static readonly string[] SignUpRoles = ["Student", "Employer"];

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly ApplicationDbContext _db;

        public AccountController(UserManager<ApplicationUser> userManager, SignInManager<ApplicationUser> signInManager, ApplicationDbContext db)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _db = db;
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Register() => View(new RegisterViewModel());

        [AllowAnonymous]
        [HttpPost]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            // FR-02-AC1: Admin (or anything else) cannot be chosen at sign-up
            if (!SignUpRoles.Contains(model.Role))
                ModelState.AddModelError(nameof(model.Role), "Choose Student or Employer.");

            // NFR-05: sign-up is refused without consent.
            // TODO(question): FSD §7.2 has no field to store the consent timestamp, so consent is enforced but not stored.
            if (!model.Consent)
                ModelState.AddModelError(nameof(model.Consent), "You must consent to the processing of your schedule and documents to sign up.");

            // FR-01-AC3: a student email must end in an Active approved school domain
            if (model.Role == "Student" && !string.IsNullOrWhiteSpace(model.Email))
            {
                var domain = model.Email[(model.Email.LastIndexOf('@') + 1)..].ToLower();
                var approved = await _db.ApprovedSchoolDomains
                    .AnyAsync(d => d.IsActive && d.Domain.ToLower() == domain);
                if (!approved)
                    ModelState.AddModelError(nameof(model.Email), "Students must sign up with an approved school email.");
            }

            if (!ModelState.IsValid)
                return View(model);

            // FR-01-AC3: each email can belong to only one account
            if (await _userManager.FindByEmailAsync(model.Email) != null)
            {
                ModelState.AddModelError(nameof(model.Email), "An account with this email already exists.");
                return View(model);
            }

            var user = new ApplicationUser { UserName = model.Email, Email = model.Email, Full_Name = model.FullName };
            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                AddErrors(result);
                return View(model);
            }

            var roleResult = await _userManager.AddToRoleAsync(user, model.Role);
            if (!roleResult.Succeeded)
            {
                // Never leave a user without a role behind.
                await _userManager.DeleteAsync(user);
                AddErrors(roleResult);
                return View(model);
            }

            await _signInManager.SignInAsync(user, isPersistent: false);

            // FR-02-AC2 / FR-02-AC3: complete the role's profile next
            return model.Role == "Student"
                ? Redirect("/Student/Profile")
                : Redirect("/Employer/Profile");
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult Login() => View(new LoginViewModel());

        [AllowAnonymous]
        [HttpPost]
        public async Task<IActionResult> Login(LoginViewModel model)
        {
            if (!ModelState.IsValid)
                return View(model);

            // FR-01-AC4: lockoutOnFailure counts failed attempts (5 fails, locked 5 minutes; set in Program.cs)
            var result = await _signInManager.PasswordSignInAsync(model.Email, model.Password, isPersistent: false, lockoutOnFailure: true);
            if (result.IsLockedOut)
            {
                ModelState.AddModelError(string.Empty, "Too many failed attempts. Your account is locked for 5 minutes.");
                return View(model);
            }
            if (!result.Succeeded)
            {
                // FR-01-AC3
                ModelState.AddModelError(string.Empty, "Invalid email or password.");
                return View(model);
            }

            // FR-01-AC1 / FR-01-AC2: each role goes to its dashboard,
            // FR-02-AC2 / FR-02-AC3: but to its profile first while onboarding is unfinished.
            var user = await _userManager.FindByNameAsync(model.Email);
            if (user != null && await _userManager.IsInRoleAsync(user, "Student"))
                return Redirect(await _db.StudentProfiles.AnyAsync(p => p.UserId == user.Id) ? "/Student/Dashboard" : "/Student/Profile");
            if (user != null && await _userManager.IsInRoleAsync(user, "Employer"))
                return Redirect(await _db.EmployerProfiles.AnyAsync(p => p.UserId == user.Id) ? "/Employer/Dashboard" : "/Employer/Profile");
            // TODO(question): there is no Admin dashboard in the MVP scope, so Admin goes to the home page.
            return Redirect("/");
        }

        [HttpPost]
        [Authorize]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return Redirect("/");
        }

        [AllowAnonymous]
        [HttpGet]
        public IActionResult AccessDenied() => View();

        private void AddErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
        }
    }
}
