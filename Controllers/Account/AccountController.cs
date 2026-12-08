using ClinicSystem.Data;
using ClinicSystem.Models.Account;
using ClinicSystem.Models.ViewModels.AccVM;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using System.Security.Claims;
using System.Security.Policy;
using System.Security.Principal;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace ClinicSystem.Controllers.Account
{
    public class AccountController(ClinicDbContext context, IConfiguration configuration, IHttpClientFactory httpClientFactory) : Controller
    {
        private sealed class RecaptchaResponse
        {
            [JsonProperty("success")]
            public bool Success { get; set; }

            [JsonProperty("error-codes")]
            public List<string>? ErrorCodes { get; set; }
        }

        // GET: /Account/Register Register page
        [HttpGet]
        public IActionResult Register()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Dashboard");
            }

            var vm = new AccRegisterVM();
            PopulateRecaptchaSiteKey(vm);
            return View(vm);
        }

        // POST: /Account/Register Register a new account
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(AccRegisterVM vm)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Dashboard");
            }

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

            // Return if invalid info
            if (!ModelState.IsValid)
            {
                PopulateRecaptchaSiteKey(vm);
                return View(vm);
            }

            var recaptchaSecretKey = GetRecaptchaSecretKey();
            if (recaptchaSecretKey is not null)
            {
                var captchaResponse = await ValidateRecaptchaAsync(recaptchaSecretKey);
                if (!captchaResponse.Success)
                {
                    ModelState.AddModelError("recaptchaerror", "reCAPTCHA validation failed. Please try again.");
                    PopulateRecaptchaSiteKey(vm);
                    return View(vm);
                }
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
        public IActionResult Login()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Dashboard");
            }

            var vm = new AccLoginVM();
            PopulateRecaptchaSiteKey(vm);
            return View(vm);
        }

        // POST: /Account/Login Authenticate user and sign in
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(AccLoginVM vm)
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                return RedirectToAction("Index", "Dashboard");
            }

            // Check if the email is registered and the password is correct
            var user = await context.Users.FirstOrDefaultAsync(u => u.Email == vm.Email);
            var hasher = new PasswordHasher<User>();

            if (user == null)
            {
                ModelState.AddModelError("Email", "Invalid email or password");
            }
            else if (user.AccountStatus == AccountStatus.Blocked)
            {
                ModelState.AddModelError("Email", "Your account has been blocked. Please contact the clinic administrator.");
            }
            else if (user.AccountStatus == AccountStatus.Deactivated)
            {
                ModelState.AddModelError("Email", "Your account is deactivated. Please contact the clinic administrator to reactivate it.");
            }
            else if (user.AccountStatus == AccountStatus.Deleted)
            {
                ModelState.AddModelError("Email", "Your account has been deleted. Please contact the clinic administrator for further assistance.");
            }
            else if (user.AccountStatus == AccountStatus.Pending)
            {
                ModelState.AddModelError("Email", "Your account is pending for deletion. Please contact the clinic administrator for further assistance.");
            }
            else if (hasher.VerifyHashedPassword(user, user.PasswordHash, vm.Password) == PasswordVerificationResult.Failed)
            {
                ModelState.AddModelError("Password", "Invalid email or password");
            }

            if (!ModelState.IsValid)
            {
                PopulateRecaptchaSiteKey(vm);
                return View(vm);
            }

            var recaptchaSecretKey = GetRecaptchaSecretKey();
            if (recaptchaSecretKey is not null)
            {
                var captchaResponse = await ValidateRecaptchaAsync(recaptchaSecretKey);
                if (!captchaResponse.Success)
                {
                    ModelState.AddModelError("recaptchaerror", "reCAPTCHA validation failed. Please try again.");
                    PopulateRecaptchaSiteKey(vm);
                    return View(vm);
                }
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

            TempData["Success"] = "You have successfully logged in.";
            return RedirectToAction("Index", "Dashboard");
        }

        // POST: /Account/Logout Sign out and go back to the login page
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            return await PerformLogoutAsync();
        }

        // GET: /Account/AccountDeletionLogout Sign out after account deletion and go back to the login page
        [HttpGet]
        public async Task<IActionResult> AccountDeletionLogout()
        {
            return await PerformLogoutAsync();
        }

        // POST: /Account/Logout Sign out and go back to the login page
        private async Task<IActionResult> PerformLogoutAsync()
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

        private string? GetRecaptchaSecretKey()
        {
            var siteKey = configuration["Recaptcha:SiteKey"];
            var secretKey = configuration["Recaptcha:SecretKey"];
            return !string.IsNullOrWhiteSpace(siteKey) && !string.IsNullOrWhiteSpace(secretKey)
                ? secretKey
                : null;
        }

        private void PopulateRecaptchaSiteKey(AccLoginVM vm)
        {
            vm.RecaptchaSiteKey = GetRecaptchaSecretKey() is null
                ? ""
                : configuration["Recaptcha:SiteKey"] ?? "";
        }

        private void PopulateRecaptchaSiteKey(AccRegisterVM vm)
        {
            vm.RecaptchaSiteKey = GetRecaptchaSecretKey() is null
                ? ""
                : configuration["Recaptcha:SiteKey"] ?? "";
        }

        private async Task<RecaptchaResponse> ValidateRecaptchaAsync(string secretKey)
        {
            var response = Request.Form["g-recaptcha-response"].ToString();
            if (string.IsNullOrWhiteSpace(response))
            {
                return new RecaptchaResponse { Success = false };
            }

            using var content = new FormUrlEncodedContent(new Dictionary<string, string>
            {
                ["secret"] = secretKey,
                ["response"] = response,
                ["remoteip"] = HttpContext.Connection.RemoteIpAddress?.ToString() ?? ""
            });

            var client = httpClientFactory.CreateClient();
            using var result = await client.PostAsync("https://www.google.com/recaptcha/api/siteverify", content);
            result.EnsureSuccessStatusCode();

            var json = await result.Content.ReadAsStringAsync();
            return JsonConvert.DeserializeObject<RecaptchaResponse>(json)
                ?? new RecaptchaResponse { Success = false };
        }
    }
}
