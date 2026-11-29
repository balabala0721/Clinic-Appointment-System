using ClinicSystem.Data;
using ClinicSystem.Models.Account;
using ClinicSystem.Models.ViewModels.AdminVM;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Text.RegularExpressions;

namespace ClinicSystem.Controllers.Admin
{
    [Authorize(Roles = "Admin")]
    public class UsersManagementController(ClinicDbContext context) : Controller
    {
        public async Task<IActionResult> Index()
        {
            var users = await context.Users.ToListAsync();

            return View(users);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == id);

            var vm = new AccEditVM
            {
                FullName = user.FullName,
                Email = user.Email,
                PhoneNo = user.PhoneNo,
                Role = user.Role,
                CreatedAt = user.CreatedAt,
                PhotoUrl = user.PhotoUrl
            };

            return View(user);
        }

        [HttpGet]
        public IActionResult Add()
        {
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Add(AccAddVM vm)
        {
            //// Basic Information Validation ////
            // Check if the email is already registered
            if (!string.IsNullOrWhiteSpace(vm.Email))
            {
                var email = vm.Email.Trim();

                if (await context.Users.AnyAsync(u => u.Email == email))
                {
                    ModelState.AddModelError("Email", "This email is already registered.");
                }
            }

            // Check if the phoneNo is already existed
            if (!string.IsNullOrWhiteSpace(vm.PhoneNo))
            {
                var phone = vm.PhoneNo.Trim();

                if (await context.Users.AnyAsync(u => u.PhoneNo == phone))
                {
                    ModelState.AddModelError("PhoneNo", "This phone number is already existed.");
                }
            }

            // If role != patient, remove validation of patient
            if (vm.Role != Role.Patient)
            {
                ModelState.Remove("IdType");
                ModelState.Remove("IdNumber");
                ModelState.Remove("Gender");
                ModelState.Remove("Nationality");
            }

            // If role != doctor, remove validation of doctor
            if (vm.Role != Role.Doctor)
            {
                ModelState.Remove("Qualifications");
                ModelState.Remove("YearsOfExperience");
                ModelState.Remove("ConsultationFee");
            }

            //// Patient Inforamtion Validation ////
            // Check if Id number match to Id type
            if (vm.Role == Role.Patient)
            {
                if (vm.IdType == IdType.NRIC && !Regex.IsMatch(vm.IdNumber, @"^(\d{12}|\d{6}-\d{2}-\d{4})$"))
                {
                    ModelState.AddModelError("IdNumber", "Invalid NRIC number.");
                }
                else if (vm.IdType == IdType.Passport && !Regex.IsMatch(vm.IdNumber, @"^[A-Z]{2}\d{5}$"))
                {
                    ModelState.AddModelError("IdNumber", "Invalid Passport number.");
                }

                // Check if emergency contact number is already existed 
                if (!string.IsNullOrWhiteSpace(vm.EmergencyContactPhone))
                {
                    var emergencyPhone = vm.EmergencyContactPhone.Trim();

                    if (await context.Patients.AnyAsync(u => u.EmergencyContactPhone == emergencyPhone))
                    {
                        ModelState.AddModelError("EmergencyContactPhone", "This phone number is already existed.");
                    }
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

            //// Add New User into database ////
            // Create User Entity
            var user = new User
            {
                UserId = newUserId,
                FullName = vm.FullName,
                Role = vm.Role,
                Email = vm.Email.Trim(),
                PhoneNo = string.IsNullOrWhiteSpace(vm.PhoneNo) ? null : vm.PhoneNo.Trim(),
            };

            // Hash password
            var hasher = new PasswordHasher<User>();
            user.PasswordHash = hasher.HashPassword(user, vm.Password);

            // Store Patient Data
            if (vm.Role == Role.Patient)
            {
                // Generate formatted PatientId (PATIENT)
                var allPatientIds = await context.Patients.Select(u => u.PatientId).ToListAsync();

                int maxNumberP = allPatientIds.Where(id => id.StartsWith("PAT") && int.TryParse(id.Substring(3), out _))
                                              .Select(id => int.Parse(id.Substring(3)))
                                              .DefaultIfEmpty(0)
                                              .Max();

                string newPatientId = $"PAT{(maxNumberP + 1):D5}";

                // Create Patient Entity
                var patientUser = new Patient
                {
                    UserId = newUserId,
                    User = user,
                    PatientId = newPatientId,
                    IdType = vm.IdType,
                    IdNumber = vm.IdNumber,
                    Nationality = vm.Nationality,
                    Gender = vm.Gender,
                    DateOfBirth = vm.DateOfBirth,
                    EmergencyContactName = vm.EmergencyContactName ?? string.Empty,
                    EmergencyContactPhone = string.IsNullOrWhiteSpace(vm.EmergencyContactPhone) ? null : vm.EmergencyContactPhone.Trim(),
                    Address = vm.Address ?? string.Empty
                };

                await context.Patients.AddAsync(patientUser);
            }
            // Store Doctor Data
            else if (vm.Role == Role.Doctor)
            {
                // Generate formatted DoctorId (DOCTOR)
                var allDoctorIds = await context.Doctors.Select(u => u.DoctorId).ToListAsync();

                int maxNumberD = allDoctorIds.Where(id => id.StartsWith("DOC") && int.TryParse(id.Substring(3), out _))
                                              .Select(id => int.Parse(id.Substring(3)))
                                              .DefaultIfEmpty(0)
                                              .Max();

                string newDoctorId = $"DOC{(maxNumberD + 1):D5}";

                // Create Doctor Entity
                var doctorUser = new Doctor
                {
                    UserId = newUserId,
                    User = user,
                    DoctorId = newDoctorId,
                    Qualifications = string.Join(";", vm.Qualifications
                                           .Where(q => !string.IsNullOrWhiteSpace(q))
                                           .Select(q => q.Trim())),
                    YearsOfExperience = vm.YearsOfExperience,
                    ConsultationFee = vm.ConsultationFee,
                    Bio = vm.Bio ?? string.Empty
                };

                await context.Doctors.AddAsync(doctorUser);
            } 
            // Store Admin(User) Data
            else if (vm.Role == Role.Admin)
            {
                await context.Users.AddAsync(user);
            }

            await context.SaveChangesAsync();

            return RedirectToAction("Index");
        }
    }
}
