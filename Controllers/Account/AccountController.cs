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

            // Check if the IC Number or Passport is already registered
            if (!string.IsNullOrWhiteSpace(vm.IdNumber))
            {
                var idNumber = vm.IdNumber.Trim();

                if (context.Patients.Any(p => p.IdNumber == idNumber))
                {
                    ModelState.AddModelError("IdNumber", "This ID number is already registered*");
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
            TempData["Success"] = "Your account is ready. Log in with your email and password.";
            return RedirectToAction("Login");
        }

        // GET: /Account/Login Login page
        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            // Already signed in: go straight to the dashboard instead of showing the form again
            if (User.Identity?.IsAuthenticated == true)
                return RedirectToAction("Index", "Dashboard");

            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        // POST: /Account/Logout Sign out and go back to the login page
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await HttpContext.SignOutAsync(CookieAuthenticationDefaults.AuthenticationScheme);
            TempData["Success"] = "You have logged out.";
            return RedirectToAction("Login");
        }

        // GET: /Account/AccessDenied Shown when a signed-in user opens a page their role can't use
        [HttpGet]
        public IActionResult AccessDenied()
        {
            Response.StatusCode = StatusCodes.Status403Forbidden;
            return View();
        }

        // A stored value that is not a real hash (e.g. an old demo placeholder) counts as a wrong
        // password instead of crashing the login page.
        private static bool PasswordMatches(PasswordHasher<User> hasher, User user, string? password)
        {
            if (string.IsNullOrEmpty(password) || string.IsNullOrWhiteSpace(user.PasswordHash)) return false;
            try
            {
                return hasher.VerifyHashedPassword(user, user.PasswordHash, password) != PasswordVerificationResult.Failed;
            }
            catch (FormatException)
            {
                return false;
            }
        }

        // POST: /Account/Login Authenticate user and sign in
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(AccLoginVM vm, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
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
            else if (!PasswordMatches(hasher, user, vm.Password))
            {
                ModelState.AddModelError("Password", "Invalid password");
            }

            if (!ModelState.IsValid || user == null)
            {
                return View(vm);
            }
                

            var claims = new List<Claim>
            {
                new Claim(ClaimTypes.NameIdentifier, user?.UserId ?? ""),
                new Claim(ClaimTypes.Name, user?.FullName ?? ""),
                new Claim(ClaimTypes.Email, user?.Email ?? ""),
                new Claim(ClaimTypes.Role, user?.Role.ToString() ?? "")
            };

            var identity = new ClaimsIdentity(claims, CookieAuthenticationDefaults.AuthenticationScheme);
            var principal = new ClaimsPrincipal(identity);

            await HttpContext.SignInAsync(CookieAuthenticationDefaults.AuthenticationScheme, principal);

            // Back to the page the user was trying to open, otherwise their dashboard
            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
                return LocalRedirect(returnUrl);
            return RedirectToAction("Index", "Dashboard");
        }
    }
}
