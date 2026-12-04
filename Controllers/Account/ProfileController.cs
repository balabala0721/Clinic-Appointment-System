using ClinicSystem.Data;
using ClinicSystem.Models.Account;
using ClinicSystem.Models.ViewModels.ProfileVM;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Microsoft.EntityFrameworkCore;

namespace ClinicSystem.Controllers.Account
{
    // "My profile" for patients and doctors. Always the signed-in user's own record
    // (the ID comes from the login cookie, never from the URL).
    [Authorize]
    public class ProfileController(ClinicDbContext context) : Controller
    {
        [Authorize(Roles = "Patient, Doctor")]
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

            var vm = new AccProfileVM
            {
                FullName = user?.FullName ?? "",
                Email = user?.Email ?? "",
                PhoneNo = user?.PhoneNo,
                PhotoUrl = user?.PhotoUrl,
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

                vm.Qualifications = (doctor.Qualifications?? "").Split(';', StringSplitOptions.RemoveEmptyEntries).ToList();
                vm.YearsOfExperience = doctor.YearsOfExperience;
                vm.ConsultationFee = doctor.ConsultationFee;
                vm.Bio = doctor.Bio;
            }

            return View(vm);
        }
    }
}
