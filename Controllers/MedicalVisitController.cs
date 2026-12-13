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
        // ADMIN - CREATE WALK-IN OR BOOKED VISIT RECORD
        // =========================================================
        [Authorize(Roles = Roles.Admin)]
        [HttpGet]
        public IActionResult Create()
        {
            return View(new MedicalVisit());
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(
            [Bind("AppointmentId,PatientId,DoctorId,Symptoms,Diagnosis,Treatment,FollowUpDate,Notes")] MedicalVisit model)
        {
            if (string.IsNullOrWhiteSpace(model.AppointmentId))
            {
                if (string.IsNullOrWhiteSpace(model.PatientId))
                    ModelState.AddModelError(nameof(model.PatientId), "Select a patient for this walk-in visit.");
                if (string.IsNullOrWhiteSpace(model.DoctorId))
                    ModelState.AddModelError(nameof(model.DoctorId), "Select a doctor for this walk-in visit.");
            }

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var result = await _medicalVisitService.CreateForAdminAsync(model, _currentUserService.UserId);
            if (result.Record == null)
            {
                ModelState.AddModelError(string.Empty, result.Error ?? "Unable to create the medical visit record.");
                return View(model);
            }

            TempData["Success"] = "Medical visit record created successfully.";
            return RedirectToAction(nameof(Details), new { id = result.Record.VisitId });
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
            return View("Fill", model);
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
                return View("Fill", model);
            }

            var result = await _medicalVisitService.FillAsync(id, model, prescriptions, doctorId);
            if (!result.Success)
            {
                ModelState.AddModelError("", result.Error ?? "Unable to save the medical visit record.");
                await PopulateFillViewDataAsync(record, doctorId);
                return View("Fill", model);
            }

            TempData["Success"] = "Medical visit record saved successfully.";
            return RedirectToAction(nameof(Details), new { id });
        }

        private async Task PopulateFillViewDataAsync(MedicalVisit record, string doctorId)
        {
            ViewBag.VisitId = record.VisitId;
            ViewBag.PatientName = record.Patient?.User?.FullName ?? record.PatientId;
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
        // ADMIN / DOCTOR - EDIT
        // =========================================================
        [Authorize(Roles = "Admin,Doctor")]
        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var record = await _medicalVisitService.GetByIdAsync(id);
            if (record == null)
            {
                return NotFound();
            }

            if (!_currentUserService.IsInRole("Admin"))
            {
                var doctorId = await _currentUserService.GetDoctorIdAsync();
                if (string.IsNullOrWhiteSpace(doctorId) || record.DoctorId != doctorId)
                {
                    return Forbid();
                }
            }

            var model = ToEditViewModel(record);
            await PopulateEditViewDataAsync(record, model);
            return View(model);
        }


        // =========================================================
        // ADMIN / DOCTOR - SAVE EDIT
        // =========================================================
        [Authorize(Roles = "Admin,Doctor")]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(
            string id,
            MedicalVisitEditViewModel updatedRecord)
        {
            var record = await _medicalVisitService.GetByIdAsync(id);
            if (record == null)
            {
                return NotFound();
            }

            if (!_currentUserService.IsInRole("Admin"))
            {
                var doctorId = await _currentUserService.GetDoctorIdAsync();
                if (string.IsNullOrWhiteSpace(doctorId) || record.DoctorId != doctorId)
                {
                    return Forbid();
                }
            }

            CopyRecordDetails(record, updatedRecord);
            updatedRecord.Prescriptions ??= new List<PrescriptionInputViewModel>();
            var prescriptions = new List<Prescription>();
            for (var index = 0; index < updatedRecord.Prescriptions.Count; index++)
            {
                var input = updatedRecord.Prescriptions[index];
                var hasDetails = !string.IsNullOrWhiteSpace(input.Dosage) ||
                    !string.IsNullOrWhiteSpace(input.Frequency) || input.DurationDays.HasValue ||
                    input.Quantity.HasValue || !string.IsNullOrWhiteSpace(input.Instructions);

                if (string.IsNullOrWhiteSpace(input.DrugId))
                {
                    if (hasDetails || !string.IsNullOrWhiteSpace(input.PrescriptionId))
                    {
                        ModelState.AddModelError($"Prescriptions[{index}].DrugId", "Select a medicine or remove this prescription.");
                    }
                    continue;
                }

                if (string.IsNullOrWhiteSpace(input.Dosage))
                    ModelState.AddModelError($"Prescriptions[{index}].Dosage", "Enter the dosage.");
                if (string.IsNullOrWhiteSpace(input.Frequency))
                    ModelState.AddModelError($"Prescriptions[{index}].Frequency", "Enter how often the medicine should be taken.");
                if (!input.Quantity.HasValue || input.Quantity < 1)
                    ModelState.AddModelError($"Prescriptions[{index}].Quantity", "Enter a quantity greater than zero.");

                prescriptions.Add(new Prescription
                {
                    PrescriptionId = input.PrescriptionId ?? "",
                    DrugId = input.DrugId,
                    Dosage = input.Dosage ?? "",
                    Frequency = input.Frequency ?? "",
                    DurationDays = input.DurationDays,
                    Quantity = input.Quantity ?? 0,
                    Instructions = input.Instructions
                });
            }

            if (_currentUserService.IsInRole(Roles.Doctor))
            {
                if (string.IsNullOrWhiteSpace(updatedRecord.Symptoms))
                    ModelState.AddModelError(nameof(updatedRecord.Symptoms), "Enter the patient's symptoms.");
                if (string.IsNullOrWhiteSpace(updatedRecord.Diagnosis))
                    ModelState.AddModelError(nameof(updatedRecord.Diagnosis), "Enter the diagnosis.");
            }

            if (!ModelState.IsValid)
            {
                CopyRecordDetails(record, updatedRecord);
                await PopulateEditViewDataAsync(record, updatedRecord);
                return View(updatedRecord);
            }

            var result = await _medicalVisitService.UpdateAsync(id, updatedRecord, prescriptions);
            if (!result.Success)
            {
                ModelState.AddModelError(string.Empty, result.Error ?? "Unable to update the medical visit record.");
                CopyRecordDetails(record, updatedRecord);
                await PopulateEditViewDataAsync(record, updatedRecord);
                return View(updatedRecord);
            }

            TempData["Success"] = "Medical visit record updated successfully.";
            return RedirectToAction(nameof(Details), new { id });
        }

        private static MedicalVisitEditViewModel ToEditViewModel(MedicalVisit record)
        {
            var model = new MedicalVisitEditViewModel
            {
                VisitId = record.VisitId,
                AppointmentId = record.AppointmentId,
                PatientId = record.PatientId,
                DoctorId = record.DoctorId,
                VisitDate = record.VisitDate,
                Symptoms = record.Symptoms,
                Diagnosis = record.Diagnosis,
                Treatment = record.Treatment,
                FollowUpDate = record.FollowUpDate,
                Notes = record.Notes,
                Patient = record.Patient,
                Doctor = record.Doctor,
                Appointment = record.Appointment,
                Prescriptions = record.Prescriptions.Select(prescription => new PrescriptionInputViewModel
                {
                    PrescriptionId = prescription.PrescriptionId,
                    DrugId = prescription.DrugId,
                    Dosage = prescription.Dosage,
                    Frequency = prescription.Frequency,
                    DurationDays = prescription.DurationDays,
                    Quantity = prescription.Quantity,
                    Instructions = prescription.Instructions
                }).ToList()
            };
            return model;
        }

        private static void CopyRecordDetails(MedicalVisit record, MedicalVisitEditViewModel model)
        {
            model.VisitId = record.VisitId;
            model.AppointmentId = record.AppointmentId;
            model.PatientId = record.PatientId;
            model.DoctorId = record.DoctorId;
            model.VisitDate = record.VisitDate;
            model.CreatedByUserId = record.CreatedByUserId;
            model.IsDeleted = record.IsDeleted;
            model.Patient = record.Patient;
            model.Doctor = record.Doctor;
            model.Appointment = record.Appointment;
        }

        private async Task PopulateEditViewDataAsync(MedicalVisit record, MedicalVisitEditViewModel model)
        {
            ViewBag.Drugs = (await _medicalVisitService.GetDrugsForPrescriptionEditAsync())
                .Select(drug => new SelectListItem
                {
                    Value = drug.DrugID,
                    Text = $"{drug.DrugName} ({drug.DrugID}) - Stock: {drug.StockQuantity}{(drug.IsActive ? "" : " - Inactive") }"
                })
                .ToList();
            ViewBag.LockedPrescriptionIds = await _medicalVisitService.GetPrescriptionIdsReferencedByInvoicesAsync(record.VisitId);
        }


        // =========================================================
        // ADMIN - BULK SOFT DELETE
        // =========================================================
        [Authorize(Roles = Roles.Admin)]
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteSelected(List<string> ids)
        {
            var selectedIds = ids?
                .Where(id => !string.IsNullOrWhiteSpace(id))
                .Distinct(StringComparer.Ordinal)
                .ToList() ?? new List<string>();

            if (selectedIds.Count == 0)
            {
                TempData["Error"] = "Select at least one medical visit record to delete.";
                return RedirectToAction(nameof(Index));
            }

            var result = await _medicalVisitService.DeleteManyAsync(selectedIds);
            if (!result.Success)
            {
                TempData["Error"] = "One or more selected medical visit records could not be found. No records were deleted.";
                return RedirectToAction(nameof(Index));
            }

            TempData["Success"] = $"Deleted {result.DeletedCount} medical visit record(s).";
            return RedirectToAction(nameof(Index));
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