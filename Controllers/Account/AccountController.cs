using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using ClinicSystem.Models.ViewModels.AccVM;
using ClinicSystem.Models.Account;
using ClinicSystem.Data;
using System.Text.RegularExpressions;

namespace ClinicSystem.Controllers.Account
{
    public class AccountController(ClinicDbContext context) : Controller
    {
        // GET: /Account/Register Register page
        [HttpGet]
        public IActionResult Register()
        {
            return View();
        }

        // POST: /Account/Register Register a new account
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(AccRegisterVM vm)
        {
            // Check if ID number format is correct and match to ID type
            if (vm.IdType == IdType.NRIC && !Regex.IsMatch(vm.IdNumber, @"^(\d{12}|\d{6}-\d{2}-\d{4})$"))
            {
                ModelState.AddModelError("IdNumber", "Invalid NRIC number");
            }
            else if (vm.IdType == IdType.Passport && !Regex.IsMatch(vm.IdNumber, @"^[A-Z]{2}\d{5}$"))
            {
                ModelState.AddModelError("IdNumber", "Invalid Passport number");
            }

            // Check if the email is already registered
            if (!string.IsNullOrWhiteSpace(vm.Email))
            {
                var email = vm.Email.Trim();

                if (context.Users.Any(u => u.Email == email))
                {
                    ModelState.AddModelError("Email", "This email is already registered*");
                }
            }

            // Retrun if invalid info
            if (!ModelState.IsValid)
            {
                return View(vm);
            }

            // Generate formatted UserId (USER)
            var allUserIds = await context.Users.Select(u => u.UserId).ToListAsync();

            int maxNumber = allUserIds.Where(id => id.StartsWith("USR") && int.TryParse(id.Substring(3), out _))
                                      .Select(id => int.Parse(id.Substring(3)))
                                      .DefaultIfEmpty(0)
                                      .Max();

            string newUserId = $"USR{(maxNumber + 1):D5}";

            // Create a new User entity
            var user = new User
            {
                UserId = newUserId,
                FullName = vm.FullName,
                Email = vm.Email
            };

            // Hash the password
            var hasher = new PasswordHasher<User>();
            user.PasswordHash = hasher.HashPassword(user, vm.Password);

            // Generate formatted PatientId (PATIENT)
            var allPatientIds = await context.Patients.Select(u => u.PatientId).ToListAsync();

            int maxNumberP = allPatientIds.Where(id => id.StartsWith("PAT") && int.TryParse(id.Substring(3), out _))
                                          .Select(id => int.Parse(id.Substring(3)))
                                          .DefaultIfEmpty(0)
                                          .Max();

            string newPatientId = $"PAT{(maxNumberP + 1):D5}";

            // Create a new Patient entity
            var patient = new Patient
            {
                User = user,
                PatientId = newPatientId,
                IdType = vm.IdType,
                IdNumber = vm.IdNumber,
                Nationality = vm.Nationality,
                Gender = vm.Gender,
                DateOfBirth = vm.DateOfBirth
            };

            // Save to database
            await context.Patients.AddAsync(patient);
            await context.SaveChangesAsync();

            // Redirect to Login page
            return RedirectToAction("Login");
        }

        // GET: /Account/Login Login page
        [HttpGet]
        public IActionResult Login()
        {
            return View();
        }

        // POST: /Account/Login Authenticate user and sign in
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(AccLoginVM vm)
        {
            // Validate the input model 
            var user =  await context.Users.FirstOrDefaultAsync(u => u.Email == vm.Email);
            var hasher = new PasswordHasher<User>();

            if (user == null)
            {
                ModelState.AddModelError("Email", "Invalid email");
            }
            else if (user.AccountStatus != AccountStatus.Active)
            {
                ModelState.AddModelError("Email", "Account is not active");
            }
            else if (hasher.VerifyHashedPassword(user, user.PasswordHash, vm.Password) == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError("Password", "Invalid password");
            }

            if (!ModelState.IsValid)
            {
                return View(vm);
            }
                

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user.UserId.ToString()),
                new Claim(ClaimTypes.Name, user.FullName),
                new Claim(ClaimTypes.Email, user.Email),
                new Claim(ClaimTypes.Role, user.Role.ToString())
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

            return RedirectToAction("Index", "Home");
        }

        // POST: /Account/Logout Sign out (the layout's "Log out" button)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            return RedirectToAction("Login");
        }

        // GET: /Account/AccessDenied Shown when a signed-in user opens a page their role cannot use
        public IActionResult AccessDenied() => View();
    }
}
