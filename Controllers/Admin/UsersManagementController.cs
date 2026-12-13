using ClinicSystem.Data;
using ClinicSystem.Models.Account;
using ClinicSystem.Models.ViewModels.AdminVM;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.RegularExpressions;

namespace ClinicSystem.Controllers.Admin
{
    [Authorize(Roles = "Admin")]
    public class UsersManagementController(ClinicDbContext context, IWebHostEnvironment en) : Controller
    {
        public async Task<IActionResult> Index()
        {
            var users = await context.Users.ToListAsync();

            return View(users);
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

            //// Patient Inforamtion Validation ////
            // Check if Id number match to Id type
            if (vm.Role == Role.Patient)
            {
                if (!string.IsNullOrWhiteSpace(vm.IdNumber))
                {
                    // Check if the IC Number or Passport is already registered
                    var idNumber = vm.IdNumber.Trim();

                    if (context.Patients.Any(p => p.IdNumber == idNumber))
                    {
                        ModelState.AddModelError("IdNumber", "This ID number is already registered*");
                    }

                    // Validate the format of the ID number based on the selected ID type
                    if (vm.IdType == IdType.NRIC && !Regex.IsMatch(vm.IdNumber, @"^(\d{12}|\d{6}-\d{2}-\d{4})$"))
                    {
                        ModelState.AddModelError("IdNumber", "Invalid NRIC number.");
                    }
                    else if (vm.IdType == IdType.Passport && !Regex.IsMatch(vm.IdNumber, @"^[A-Z]{2}\d{5}$"))
                    {
                        ModelState.AddModelError("IdNumber", "Invalid Passport number.");
                    }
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

            // A doctor must belong to an existing specialisation (database foreign key)
            if (vm.Role == Role.Doctor)
            {
                if (string.IsNullOrWhiteSpace(vm.SpecialisationId) || !await context.Specialisations.AnyAsync(s => s.SpecialisationId == vm.SpecialisationId))
                {
                    ModelState.AddModelError("SpecialisationId", "Choose the doctor's specialisation.");
                }

                vm.Qualifications = (vm.Qualifications ?? new())
                    .Where(q => !string.IsNullOrWhiteSpace(q))
                    .Select(q => q.Trim())
                    .ToList();

                if (vm.Qualifications.Count == 0)
                {
                    ModelState.AddModelError("Qualifications", "Qualifications is required and at least one qualification.");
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
                ModelState.Remove("SpecialisationId");
                ModelState.Remove("Qualifications");
                ModelState.Remove("YearsOfExperience");
                ModelState.Remove("ConsultationFee");
            }

            // Retrun if invalid info
            if (!ModelState.IsValid)
            {
                return View(vm);
            }

            // Default placeholder image if no file is uploaded
            string savedPhotoPath = "/images/UsersPhotoPlaceholder.jpg";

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

                savedPhotoPath = $"/images/{uniqueFileName}";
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
                PhotoUrl = savedPhotoPath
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
                    Bio = vm.Bio ?? string.Empty,
                    SpecialisationId = vm.SpecialisationId!
                };

                await context.Doctors.AddAsync(doctorUser);
            }
            // Store Admin(User) Data
            else if (vm.Role == Role.Admin)
            {
                await context.Users.AddAsync(user);
            }

            await context.SaveChangesAsync();

            TempData["Success"] = $"{vm.FullName} was added as {(vm.Role == Role.Admin ? "an administrator" : "a " + vm.Role.ToString().ToLowerInvariant())}.";
            return RedirectToAction("Index");
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == id);

            if (user == null)
            {
                return NotFound();
            }

            var vm = new AccEditVM
            {
                UserId = user.UserId,
                FullName = user.FullName,
                Email = user.Email,
                PhoneNo = user.PhoneNo,
                Role = user.Role,
                CreatedAt = user.CreatedAt,
                PhotoUrl = user.PhotoUrl,
                AccountStatus = user.AccountStatus
            };

            if (user.Role == Role.Patient)
            {
                var patient = await context.Patients.FirstOrDefaultAsync(p => p.UserId == id);

                if (patient != null)
                {
                    vm.IdType = patient.IdType;
                    vm.IdNumber = patient.IdNumber;
                    vm.Gender = patient.Gender;
                    vm.DateOfBirth = patient.DateOfBirth;
                    vm.EmergencyContactName = patient.EmergencyContactName;
                    vm.EmergencyContactPhone = patient.EmergencyContactPhone;
                    vm.Nationality = patient.Nationality;
                    vm.Address = patient.Address;
                }
            }
            else if (user.Role == Role.Doctor)
            {
                var doctor = await context.Doctors.FirstOrDefaultAsync(p => p.UserId == id);

                if (doctor != null)
                {
                    vm.SpecialisationId = doctor.SpecialisationId;
                    vm.Qualifications = (doctor.Qualifications ?? "").Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).ToList();
                    vm.YearsOfExperience = doctor.YearsOfExperience;
                    vm.ConsultationFee = doctor.ConsultationFee;
                    vm.Bio = doctor.Bio;
                }
            }

            return View(vm);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(AccEditVM vm)
        {
            var user = await context.Users.FindAsync(vm.UserId);

            if (user == null)
            {
                return NotFound();
            }

            vm.Role = user.Role;
            vm.PhotoUrl = user.PhotoUrl;

            //// Basic Information Validation ////
            // Check if the email is already registered
            if (!string.IsNullOrWhiteSpace(vm.Email))
            {
                var email = vm.Email.Trim();

                if (await context.Users.AnyAsync(u => u.Email == email && u.UserId != vm.UserId))
                {
                    ModelState.AddModelError("Email", "This email is already registered.");
                }
            }

            // Check if the phoneNo is already existed
            if (!string.IsNullOrWhiteSpace(vm.PhoneNo))
            {
                var phone = vm.PhoneNo.Trim();

                if (await context.Users.AnyAsync(u => u.PhoneNo == phone && u.UserId != vm.UserId))
                {
                    ModelState.AddModelError("PhoneNo", "This phone number is already existed.");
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

            // If role != patient, remove validation of patient
            if (vm.Role != Role.Patient)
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
            if (vm.Role != Role.Doctor)
            {
                ModelState.Remove("SpecialisationId");
                ModelState.Remove("Qualifications");
                ModelState.Remove("YearsOfExperience");
                ModelState.Remove("ConsultationFee");
            }
            else if (string.IsNullOrWhiteSpace(vm.SpecialisationId)
                || !await context.Specialisations.AnyAsync(s => s.SpecialisationId == vm.SpecialisationId))
            {
                ModelState.AddModelError("SpecialisationId", "Choose a valid specialisation.");
            }

            if (vm.Role == Role.Doctor)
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
            if (vm.Role == Role.Patient)
            {
                // Check if emergency contact number is already existed
                if (!string.IsNullOrWhiteSpace(vm.EmergencyContactPhone))
                {
                    var emergencyPhone = vm.EmergencyContactPhone.Trim();

                    if (await context.Patients.AnyAsync(u => u.EmergencyContactPhone == emergencyPhone && u.UserId != vm.UserId))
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

            //// Save User into database ////
            user.FullName = vm.FullName;
            user.Email = vm.Email.Trim();
            user.PhoneNo = string.IsNullOrWhiteSpace(vm.PhoneNo) ? null : vm.PhoneNo.Trim();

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

            // Update Patient Data
            if (vm.Role == Role.Patient)
            {
                var patient = await context.Patients.FirstOrDefaultAsync(p => p.UserId == vm.UserId);

                if (patient == null)
                {
                    return NotFound();
                }

                patient.Nationality = vm.Nationality;
                patient.Gender = vm.Gender;
                patient.DateOfBirth = vm.DateOfBirth;
                patient.EmergencyContactName = vm.EmergencyContactName;
                patient.EmergencyContactPhone = string.IsNullOrWhiteSpace(vm.EmergencyContactPhone) ? null : vm.EmergencyContactPhone.Trim();
                patient.Address = vm.Address ?? string.Empty;

            }
            // Update Doctor Data
            else if (vm.Role == Role.Doctor)
            {
                var doctor = await context.Doctors.FirstOrDefaultAsync(d => d.UserId == vm.UserId);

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
                doctor.Bio = vm.Bio ?? string.Empty;
            }

            await context.SaveChangesAsync();

            TempData["Success"] = $"Changes to {vm.FullName} saved.";
            return RedirectToAction("Index");
        }

        // POST: /UsersManagement/Delete Delete a user account
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == id);

            if (user == null)
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (currentUserId == user.UserId)
            {
                TempData["Error"] = "You cannot delete your own account.";
                return RedirectToAction("Edit", new { id = user.UserId });
            }

            user.AccountStatus = AccountStatus.Deleted;
            await context.SaveChangesAsync();


            TempData["Success"] = $"{user.FullName} has been deleted.";
            return RedirectToAction("Index");
        }

        // Block or Unblock a user account
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Block(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == id);

            if (user == null)
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (currentUserId == user.UserId)
            {
                TempData["Error"] = "You cannot block/unblock your own account.";
                return RedirectToAction("Edit", new { id = user.UserId });
            }

            if (user.AccountStatus == AccountStatus.Blocked)
            {
                user.AccountStatus = AccountStatus.Active;

                TempData["Success"] = $"{user.FullName} has been unblocked.";
            }
            else if (user.AccountStatus == AccountStatus.Active)
            {
                user.AccountStatus = AccountStatus.Blocked;

                TempData["Success"] = $"{user.FullName} has been blocked.";
            }
            await context.SaveChangesAsync();

            return RedirectToAction("Index");
        }

        // POST: /UsersManagement/Deactivate Deactivate or Reactivate a user account
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == id);

            if (user == null)
            {
                return NotFound();
            }

            var currentUserId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            if (currentUserId == user.UserId)
            {
                TempData["Error"] = "You cannot deactivate/reactivate your own account.";
                return RedirectToAction("Edit", new { id = user.UserId });
            }
            else
            {
                if (user.AccountStatus == AccountStatus.Deactivated)
                {
                    user.AccountStatus = AccountStatus.Active;
                    TempData["Success"] = $"{user.FullName} has been reactivated.";
                }
                else if (user.AccountStatus == AccountStatus.Active)
                {
                    user.AccountStatus = AccountStatus.Deactivated;
                    TempData["Success"] = $"{user.FullName} has been deactivated.";
                }

                await context.SaveChangesAsync();
                return RedirectToAction("Index");
            }
        }

        // POST: /UsersManagement/ApproveDelete Approve user account deletion request
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ApproveDelete(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == id);

            if (user == null)
            {
                return NotFound();
            }

            user.AccountStatus = AccountStatus.Deleted;
            await context.SaveChangesAsync();

            TempData["Success"] = $"{user.FullName}'s account deletion request has been approved.";
            return RedirectToAction("Index");
        }

        // POST: /UsersManagement/RejectDelete Reject user account deletion request
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectDelete(string id)
        {
            if (string.IsNullOrEmpty(id))
            {
                return NotFound();
            }

            var user = await context.Users.FirstOrDefaultAsync(u => u.UserId == id);

            if (user == null)
            {
                return NotFound();
            }

            user.AccountStatus = AccountStatus.Active;
            await context.SaveChangesAsync();

            TempData["Success"] = $"{user.FullName}'s account deletion request has been rejected.";
            return RedirectToAction("Index");
        }
    }
}
