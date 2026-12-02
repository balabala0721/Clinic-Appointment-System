
using ClinicSystem.Models.Entities;
using ClinicSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicSystem.Controllers
{
    [Authorize]
    public class MedicalVisitController : Controller
    {
        private readonly MedicalVisitService _medicalVisitService;
        private readonly CurrentUserService _currentUserService;

        public MedicalVisitController(
            MedicalVisitService medicalVisitService,
            CurrentUserService currentUserService)
        {
            _medicalVisitService = medicalVisitService;
            _currentUserService = currentUserService;
        }

        // ADMIN: View all medical visit records
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index()
        {
            var records = await _medicalVisitService.GetAllAsync();
            return View(records);
        }

        // ADMIN, DOCTOR, PATIENT: View permitted records
        [Authorize(Roles = "Admin,Doctor,Patient")]
        public async Task<IActionResult> MyRecords()
        {
            if (_currentUserService.IsInRole("Admin"))
            {
                var allRecords = await _medicalVisitService.GetAllAsync();
                return View("Index", allRecords);
            }

            if (_currentUserService.IsInRole("Doctor"))
            {
                var doctorId = await _currentUserService.GetDoctorIdAsync();

                if (string.IsNullOrWhiteSpace(doctorId))
                    return Forbid();

                var doctorRecords =
                    await _medicalVisitService.GetByDoctorIdAsync(doctorId);

                return View("Index", doctorRecords);
            }

            if (_currentUserService.IsInRole("Patient"))
            {
                var patientId = await _currentUserService.GetPatientIdAsync();

                if (string.IsNullOrWhiteSpace(patientId))
                    return Forbid();

                var patientRecords =
                    await _medicalVisitService.GetByPatientIdAsync(patientId);

                return View("Index", patientRecords);
            }

            return Forbid();
        }

        // ADMIN, DOCTOR, PATIENT: View one permitted record
        [Authorize(Roles = "Admin,Doctor,Patient")]
        public async Task<IActionResult> Details(string id)
        {
            var record = await _medicalVisitService.GetByIdAsync(id);

            if (record == null)
                return NotFound();

            if (_currentUserService.IsInRole("Doctor"))
            {
                var doctorId = await _currentUserService.GetDoctorIdAsync();

                if (string.IsNullOrWhiteSpace(doctorId) || record.DoctorId != doctorId)
                    return Forbid();
            }
            else if (_currentUserService.IsInRole("Patient"))
            {
                var patientId = await _currentUserService.GetPatientIdAsync();

                if (string.IsNullOrWhiteSpace(patientId) || record.PatientId != patientId)
                    return Forbid();
            }

            return View(record);
        }


        // ADMIN: Display the Create Medical Visit form
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public IActionResult Create()
        {
            return View();
        }

        // ADMIN: Save a new Medical Visit record
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("AppointmentId,PatientId,DoctorId,Symptoms,Diagnosis,Treatment,FollowUpDate,Notes")]
    MedicalVisit record)
        {
            if (!ModelState.IsValid)
                return View(record);

            var createdRecord = await _medicalVisitService.CreateAsync(
                record,
                _currentUserService.UserId
            );

            if (createdRecord == null)
            {
                ModelState.AddModelError(
                    "",
                    "Unable to create the medical visit record. The appointment may not exist or already have a record."
                );

                return View(record);
            }

            TempData["Success"] = "Medical visit record created successfully.";

            return RedirectToAction(nameof(Index));
        }


        // ADMIN: Display delete confirmation page
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Delete(string id)
        {
            var record = await _medicalVisitService.GetByIdAsync(id);

            if (record == null)
                return NotFound();

            return View(record);
        }


        // ADMIN: Display the Edit Medical Visit form
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var record = await _medicalVisitService.GetByIdAsync(id);

            if (record == null)
                return NotFound();

            return View(record);
        }

        // ADMIN: Save updated Medical Visit information
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            string id,
            [Bind("Symptoms,Diagnosis,Treatment,FollowUpDate,Notes")]
        MedicalVisit updatedRecord)
        {
            if (!ModelState.IsValid)
                return View(updatedRecord);

            var success = await _medicalVisitService.UpdateAsync(
                id,
                updatedRecord
            );

            if (!success)
                return NotFound();

            TempData["Success"] = "Medical visit record updated successfully.";

            return RedirectToAction(nameof(Details), new { id });
        }


        // ADMIN: Confirm and delete the record
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var success = await _medicalVisitService.DeleteAsync(id);

            if (!success)
                return NotFound();

            TempData["Success"] = "Medical visit record deleted successfully.";

            return RedirectToAction(nameof(Index));
        }

    }
}
