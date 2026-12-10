using ClinicSystem.Data;
using ClinicSystem.Models.Account;
using ClinicSystem.Models.ViewModels.ProfileVM;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace ClinicSystem.Controllers.Account
{
    [Authorize(Roles = "Patient, Doctor")]
    public class ProfileController(ClinicDbContext context, IWebHostEnvironment en) : Controller
    {
        // GET: Profile/Index
        [HttpGet]
        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // User is not authenticated, redirect to login page
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == userId);

            if (user == null)
            {
                return NotFound();
            }

            var vm = new AccProfileViewVM
            {
                Role = user.Role,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNo = user.PhoneNo,
                PhotoUrl = user.PhotoUrl,
            };

            // If the user is Patient, save the patient-specific information to the view model
            if (user?.Role.ToString() == "Patient")
            {
                var patient = await context.Patients.FirstOrDefaultAsync(p => p.UserId == userId);

                if (patient == null)
                {
                    return NotFound();
                }

                vm.IdType = patient.IdType;
                vm.IdNumber = patient.IdNumber;
                vm.Gender = patient.Gender;
                vm.DateOfBirth = patient.DateOfBirth;
                vm.EmergencyContactName = patient.EmergencyContactName;
                vm.EmergencyContactPhone = patient.EmergencyContactPhone;
                vm.Nationality = patient.Nationality;
                vm.Address = patient.Address;
            }
            // If the user is Doctor, save the doctor-specific information to the view model
            else if (user?.Role.ToString() == "Doctor")
            {
                var doctor = await context.Doctors.FirstOrDefaultAsync(d => d.UserId == userId);

                if (doctor == null)
                {
                    return NotFound();
                }

                vm.SpecialisationId = doctor.SpecialisationId;
                vm.Qualifications = (doctor.Qualifications ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
                vm.YearsOfExperience = doctor.YearsOfExperience;
                vm.ConsultationFee = doctor.ConsultationFee;
                vm.Bio = doctor.Bio;
            }

            return View(vm);
        }

        // GET: Profile/Edit
        [HttpGet]
        public IActionResult Edit()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            // User is not authenticated, redirect to login page
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var user = context.Users.FirstOrDefault(u => u.UserId == userId);

            if (user == null)
            {
                return NotFound();
            }

            var vm = new AccProfileEditVM
            {
                UserId = user.UserId,
                Role = user.Role,
                FullName = user?.FullName ?? "",
                Email = user?.Email ?? "",
                PhoneNo = user?.PhoneNo ?? "",
                PhotoUrl = user?.PhotoUrl ?? ""
            };

            // If the user is Patient, save the patient-specific information to the view model
            if (user?.Role.ToString() == "Patient")
            {
                var patient = context.Patients.FirstOrDefault(p => p.UserId == userId);

                if (patient == null)
                {
                    return NotFound();
                }

                vm.IdType = patient.IdType;
                vm.IdNumber = patient.IdNumber;
                vm.Gender = patient.Gender;
                vm.DateOfBirth = patient.DateOfBirth;
                vm.EmergencyContactName = patient.EmergencyContactName;
                vm.EmergencyContactPhone = patient.EmergencyContactPhone;
                vm.Nationality = patient.Nationality;
                vm.Address = patient.Address;
            }

            // If the user is Doctor, save the doctor-specific information to the view model
            else if (user?.Role.ToString() == "Doctor")
            {
                var doctor = context.Doctors.FirstOrDefault(d => d.UserId == userId);

                if (doctor == null)
                {
                    return NotFound();
                }

                vm.SpecialisationId = doctor.SpecialisationId;
                vm.Qualifications = (doctor.Qualifications ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
                vm.YearsOfExperience = doctor.YearsOfExperience;
                vm.ConsultationFee = doctor.ConsultationFee;
                vm.Bio = doctor.Bio;
            }

            return View(vm);
        }

        // POST: Profile/Edit
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AccProfileEditVM vm)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // User is not authenticated, redirect to login page
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == userId);

            if (user == null)
            {
                return NotFound();
            }

            var currentRole = user.Role;

            //// Basic Information Validation ////
            // Check if the email is already registered
            if (!string.IsNullOrWhiteSpace(vm.Email))
            {
                var email = vm.Email.Trim();

                if (await context.Users.AnyAsync(u => u.Email == email && u.UserId != userId))
                {
                    ModelState.AddModelError("Email", "This email is already registered.");
                }
            }

            // If role != patient, remove validation of patient
            if (user.Role != Role.Patient)
            {
                ModelState.Remove("IdType");
                ModelState.Remove("IdNumber");
                ModelState.Remove("Gender");
                ModelState.Remove("Nationality");
                ModelState.Remove("DateOfBirth");
                ModelState.Remove("EmergencyContactName");
                ModelState.Remove("EmergencyContactPhone");
                ModelState.Remove("Address");
            }

            // If role != doctor, remove validation of doctor
            if (user.Role != Role.Doctor)
            {
                ModelState.Remove("SpecialisationId");
                ModelState.Remove("Qualifications");
                ModelState.Remove("YearsOfExperience");
                ModelState.Remove("ConsultationFee");
            }
            else if (string.IsNullOrWhiteSpace(vm.SpecialisationId) || !await context.Specialisations.AnyAsync(s => s.SpecialisationId == vm.SpecialisationId))
            {
                ModelState.AddModelError("SpecialisationId", "Choose a valid specialisation.");
            }

            if (user.Role == Role.Doctor)
            {
                vm.Qualifications = (vm.Qualifications ?? new())
                    .Where(q => !string.IsNullOrWhiteSpace(q))
                    .Select(q => q.Trim())
                    .ToList();

                if (vm.Qualifications.Count == 0)
                {
                    ModelState.AddModelError("Qualifications", "Qualifications is required and at least one qualification.");
                }
            }

            //// Patient Inforamtion Validation ////
            if (user.Role == Role.Patient)
            {
                // Check if emergency contact number is already existed 
                if (!string.IsNullOrWhiteSpace(vm.EmergencyContactPhone))
                {
                    var emergencyPhone = vm.EmergencyContactPhone.Trim();

                    if (await context.Patients.AnyAsync(u => u.EmergencyContactPhone == emergencyPhone && u.UserId != userId))
                    {
                        ModelState.AddModelError("EmergencyContactPhone", "This phone number is already existed.");
                    }
                }
            }

            // Validate the uploaded photo file
            if (vm.PhotoFile != null && vm.PhotoFile.Length > 0)
            {
                var allowedExtensions = new[] { ".jpg", ".jpeg", ".png" };
                var extension = Path.GetExtension(vm.PhotoFile.FileName).ToLowerInvariant();

                if (!allowedExtensions.Contains(extension))
                {
                    ModelState.AddModelError("PhotoFile", "Only JPG, JPEG and PNG images are allowed.");
                }
                else if (vm.PhotoFile.Length > 2 * 1024 * 1024)
                {
                    ModelState.AddModelError("PhotoFile", "Image size must not exceed 2MB.");
                }
            }

            // Password Validation
            var hasher = new PasswordHasher<User>();

            if (string.IsNullOrWhiteSpace(vm.OldPassword) && string.IsNullOrWhiteSpace(vm.NewPassword) && string.IsNullOrWhiteSpace(vm.ConfirmNewPassword))
            {
                ModelState.Remove("OldPassword");
                ModelState.Remove("NewPassword");
                ModelState.Remove("ConfirmNewPassword");
            }
            else
            {
                // If any of the password fields are filled, all three fields must be filled
                if (string.IsNullOrWhiteSpace(vm.OldPassword))
                {
                    ModelState.AddModelError("OldPassword", "Old password is required.");
                }
                if (string.IsNullOrWhiteSpace(vm.NewPassword))
                {
                    ModelState.AddModelError("NewPassword", "New password is required.");
                }
                if (string.IsNullOrWhiteSpace(vm.ConfirmNewPassword))
                {
                    ModelState.AddModelError("ConfirmNewPassword", "Confirm new password is required.");
                }

                if (!string.IsNullOrWhiteSpace(vm.OldPassword) && !string.IsNullOrWhiteSpace(vm.NewPassword) && !string.IsNullOrWhiteSpace(vm.ConfirmNewPassword))
                {
                    // Check if the old password is correct
                    if (hasher.VerifyHashedPassword(user, user.PasswordHash, vm.OldPassword) == PasswordVerificationResult.Failed)
                    {
                        ModelState.AddModelError("OldPassword", "Old password is incorrect.");
                    }
                    else if (vm.NewPassword == vm.OldPassword)
                    {
                        // Check if the new password is the same as the old password
                        ModelState.AddModelError("NewPassword", "New password cannot be the same as the old password.");
                    }
                }
            }

            if (!ModelState.IsValid)
            {
                vm.PhotoUrl = user.PhotoUrl;
                return View(vm);
            }

            //// Save User into database ////
            user.FullName = vm.FullName;
            user.Email = vm.Email.Trim();
            user.PhoneNo = string.IsNullOrWhiteSpace(vm.PhoneNo) ? null : vm.PhoneNo.Trim();
            user.PasswordHash = string.IsNullOrWhiteSpace(vm.NewPassword) ? user.PasswordHash : hasher.HashPassword(user, vm.NewPassword);

            // Save the uploaded photo file and update the user's PhotoUrl
            if (vm.PhotoFile != null && vm.PhotoFile.Length > 0)
            {
                string uploadsFolder = Path.Combine(en.WebRootPath, "images");
                Directory.CreateDirectory(uploadsFolder);

                string uniqueFileName = Guid.NewGuid().ToString() + "_" + Path.GetFileName(vm.PhotoFile.FileName);
                string filePath = Path.Combine(uploadsFolder, uniqueFileName);

                await using (var fileStream = new FileStream(filePath, FileMode.Create))
                {
                    await vm.PhotoFile.CopyToAsync(fileStream);
                }

                user.PhotoUrl = $"/images/{uniqueFileName}";
            }

            // If the user is Patient, update the patient-specific information
            if (user.Role.ToString() == "Patient")
            {
                var patient = await context.Patients.FirstOrDefaultAsync(p => p.UserId == userId);

                if (patient == null)
                {
                    return NotFound();
                }

                patient.IdType = vm.IdType;
                patient.IdNumber = vm.IdNumber;
                patient.Gender = vm.Gender;
                patient.DateOfBirth = vm.DateOfBirth;
                patient.EmergencyContactName = vm.EmergencyContactName;
                patient.EmergencyContactPhone = vm.EmergencyContactPhone;
                patient.Nationality = vm.Nationality;
                patient.Address = vm.Address;
            }

            // If the user is Doctor, update the doctor-specific information
            else if (user.Role.ToString() == "Doctor")
            {
                var doctor = await context.Doctors.FirstOrDefaultAsync(d => d.UserId == userId);

                if (doctor == null)
                {
                    return NotFound();
                }

                doctor.SpecialisationId = vm.SpecialisationId!;
                doctor.Qualifications = string.Join(";", (vm.Qualifications ?? new())
                                              .Where(q => !string.IsNullOrWhiteSpace(q))
                                              .Select(q => q.Trim()));
                doctor.YearsOfExperience = vm.YearsOfExperience;
                doctor.ConsultationFee = vm.ConsultationFee;
                doctor.Bio = vm.Bio;
            }

            await context.SaveChangesAsync();
            TempData["SuccessMessage"] = "Profile has been updated successfully.";
            return RedirectToAction("Index", "Profile");
        }

        // POST: Profile/Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            // User is not authenticated, redirect to login page
            if (userId == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == userId);

            if (user == null)
            {
                return NotFound();
            }

            user.AccountStatus = AccountStatus.Pending;
            await context.SaveChangesAsync();

            TempData["SuccessMessage"] = "Your account deletion request has been submitted to administration successfully.";
            return RedirectToAction("AccountDeletionLogout", "Account");
        }
    }
}
