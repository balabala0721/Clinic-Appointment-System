using ClinicSystem.Models.Entities;
using ClinicSystem.Models.ViewModels;
using ClinicSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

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


        // =========================================================
        // ADMIN - VIEW ALL RECORDS
        // =========================================================
        [Authorize(Roles = "Admin")]
        public async Task<IActionResult> Index()
        {
            var records = await _medicalVisitService.GetAllAsync();

            return View(records);
        }


        // =========================================================
        // ADMIN / DOCTOR / PATIENT - VIEW THEIR PERMITTED RECORDS
        // =========================================================
        [Authorize(Roles = "Admin,Doctor,Patient")]
        public async Task<IActionResult> MyRecords()
        {
            if (_currentUserService.IsInRole("Admin"))
            {
                var records = await _medicalVisitService.GetAllAsync();

                return View("Index", records);
            }


            if (_currentUserService.IsInRole("Doctor"))
            {
                var doctorId =
                    await _currentUserService.GetDoctorIdAsync();

                if (string.IsNullOrWhiteSpace(doctorId))
                {
                    return Forbid();
                }

                var records =
                    await _medicalVisitService.GetByDoctorIdAsync(doctorId);

                return View("Index", records);
            }


            if (_currentUserService.IsInRole("Patient"))
            {
                var patientId =
                    await _currentUserService.GetPatientIdAsync();

                if (string.IsNullOrWhiteSpace(patientId))
                {
                    return Forbid();
                }

                var records =
                    await _medicalVisitService.GetByPatientIdAsync(patientId);

                return View("Index", records);
            }

            return Forbid();
        }


        // =========================================================
        // DOCTOR - CREATE FORM
        // =========================================================
        [Authorize(Roles = "Doctor")]
        [HttpGet]
        public IActionResult Create()
        {
            TempData["Info"] = "Medical visit records are created automatically when an appointment is booked. Select an eligible record to fill it in.";
            return RedirectToAction(nameof(MyRecords));
        }

        [Authorize(Roles = "Doctor")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Create(MedicalVisitCreateViewModel model)
        {
            TempData["Info"] = "Medical visit records are created automatically when an appointment is booked. Select an eligible record to fill it in.";
            return RedirectToAction(nameof(MyRecords));
        }

        [Authorize(Roles = "Doctor")]
        [HttpGet]
        public async Task<IActionResult> Fill(string id)
        {
            var doctorId = await _currentUserService.GetDoctorIdAsync();
            if (string.IsNullOrWhiteSpace(doctorId))
            {
                return Forbid();
            }

            var record = await _medicalVisitService.GetByIdAsync(id);
            if (record == null)
            {
                return NotFound();
            }
            if (record.DoctorId != doctorId)
            {
                return Forbid();
            }

            var model = new MedicalVisitCreateViewModel
            {
                AppointmentId = record.AppointmentId ?? "",
                Symptoms = record.Symptoms,
                Diagnosis = record.Diagnosis,
                Treatment = record.Treatment,
                FollowUpDate = record.FollowUpDate,
                Notes = record.Notes
            };
            await PopulateFillViewDataAsync(record, doctorId);
            return View("Create", model);
        }

        [Authorize(Roles = "Doctor")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Fill(string id, MedicalVisitCreateViewModel model)
        {
            var doctorId = await _currentUserService.GetDoctorIdAsync();
            if (string.IsNullOrWhiteSpace(doctorId))
            {
                return Forbid();
            }

            model.Prescriptions ??= new List<PrescriptionInputViewModel>();
            var prescriptions = new List<Prescription>();
            for (var index = 0; index < model.Prescriptions.Count; index++)
            {
                var input = model.Prescriptions[index];
                var hasPrescriptionDetails =
                    !string.IsNullOrWhiteSpace(input.Dosage) ||
                    !string.IsNullOrWhiteSpace(input.Frequency) ||
                    input.DurationDays.HasValue ||
                    input.Quantity.HasValue ||
                    !string.IsNullOrWhiteSpace(input.Instructions);

                if (string.IsNullOrWhiteSpace(input.DrugId))
                {
                    if (hasPrescriptionDetails)
                    {
                        ModelState.AddModelError($"Prescriptions[{index}].DrugId", "Select a drug for this prescription.");
                    }
                    continue;
                }

                if (string.IsNullOrWhiteSpace(input.Dosage))
                    ModelState.AddModelError($"Prescriptions[{index}].Dosage", "Enter the dosage.");
                if (string.IsNullOrWhiteSpace(input.Frequency))
                    ModelState.AddModelError($"Prescriptions[{index}].Frequency", "Enter the frequency.");
                if (!input.Quantity.HasValue || input.Quantity < 1)
                    ModelState.AddModelError($"Prescriptions[{index}].Quantity", "Enter a quantity greater than zero.");

                prescriptions.Add(new Prescription
                {
                    DrugId = input.DrugId,
                    Dosage = input.Dosage ?? "",
                    Frequency = input.Frequency ?? "",
                    DurationDays = input.DurationDays,
                    Quantity = input.Quantity ?? 0,
                    Instructions = input.Instructions
                });
            }

            var record = await _medicalVisitService.GetByIdAsync(id);
            if (record == null)
                return NotFound();
            if (record.DoctorId != doctorId)
                return Forbid();

            if (!ModelState.IsValid)
            {
                await PopulateFillViewDataAsync(record, doctorId);
                return View("Create", model);
            }

            var result = await _medicalVisitService.FillAsync(id, model, prescriptions, doctorId);
            if (!result.Success)
            {
                ModelState.AddModelError("", result.Error ?? "Unable to save the medical visit record.");
                await PopulateFillViewDataAsync(record, doctorId);
                return View("Create", model);
            }

            TempData["Success"] = "Medical visit record saved successfully.";
            return RedirectToAction(nameof(Details), new { id });
        }

        private async Task PopulateFillViewDataAsync(MedicalVisit record, string doctorId)
        {
            ViewBag.VisitId = record.VisitId;
            ViewBag.AppointmentText = record.Appointment == null
                ? record.AppointmentId ?? "Walk-in"
                : $"{record.AppointmentId} - {record.Appointment.AppointmentDate:dd/MM/yyyy} {record.Appointment.StartTime:hh\\:mm}";
            ViewBag.HasPrescriptions = record.Prescriptions.Count > 0;
            ViewBag.ExistingPrescriptions = record.Prescriptions;

            var drugs = await _medicalVisitService.GetActiveDrugsAsync();
            ViewBag.Drugs = drugs
                .Select(drug => new SelectListItem
                {
                    Value = drug.DrugID,
                    Text = $"{drug.DrugName} ({drug.DrugID}) - Stock: {drug.StockQuantity}"
                })
                .ToList();
        }


        // =========================================================
        // ADMIN / DOCTOR / PATIENT - DETAILS
        // =========================================================
        [Authorize(Roles = "Admin,Doctor,Patient")]
        public async Task<IActionResult> Details(string id)
        {
            var record =
                await _medicalVisitService.GetByIdAsync(id);

            if (record == null)
            {
                return NotFound();
            }


            if (!_currentUserService.IsInRole("Admin"))
            {
                // Doctors can only view their own records.
                if (_currentUserService.IsInRole("Doctor"))
                {
                    var doctorId =
                        await _currentUserService.GetDoctorIdAsync();

                    if (string.IsNullOrWhiteSpace(doctorId) ||
                        record.DoctorId != doctorId)
                    {
                        return Forbid();
                    }
                }

                // Patients can only view their own records.
                if (_currentUserService.IsInRole("Patient"))
                {
                    var patientId =
                        await _currentUserService.GetPatientIdAsync();

                    if (string.IsNullOrWhiteSpace(patientId) ||
                        record.PatientId != patientId)
                    {
                        return Forbid();
                    }
                }
            }

            return View(record);
        }


        // =========================================================
        // ADMIN - EDIT
        // =========================================================
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var record =
                await _medicalVisitService.GetByIdAsync(id);

            if (record == null)
            {
                return NotFound();
            }

            return View(record);
        }


        // =========================================================
        // ADMIN - SAVE EDIT
        // =========================================================
        [Authorize(Roles = "Admin")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            string id,
            MedicalVisit updatedRecord)
        {
            if (!ModelState.IsValid)
            {
                return View(updatedRecord);
            }

            var success =
                await _medicalVisitService.UpdateAsync(
                    id,
                    updatedRecord);

            if (!success)
            {
                return NotFound();
            }

            TempData["Success"] =
                "Medical visit record updated successfully.";

            return RedirectToAction(
                nameof(Details),
                new { id });
        }


        // =========================================================
        // ADMIN - DELETE CONFIRMATION
        // =========================================================
        [Authorize(Roles = "Admin")]
        [HttpGet]
        public async Task<IActionResult> Delete(string id)
        {
            var record =
                await _medicalVisitService.GetByIdAsync(id);

            if (record == null)
            {
                return NotFound();
            }

            return View(record);
        }


        // =========================================================
        // ADMIN - SOFT DELETE
        // =========================================================
        [Authorize(Roles = "Admin")]
        [HttpPost, ActionName("Delete")]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteConfirmed(string id)
        {
            var success =
                await _medicalVisitService.DeleteAsync(id);

            if (!success)
            {
                return NotFound();
            }

            TempData["Success"] =
                "Medical visit record deleted successfully.";

            return RedirectToAction(nameof(Index));
        }
    }
}