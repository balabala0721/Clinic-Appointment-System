using ClinicSystem.Services;
using ClinicSystem.Data;
using ClinicSystem.Helpers;
using ClinicSystem.Models.Entities;
using ClinicSystem.Models.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using System.IO.Compression;
using System.Security.Claims;

namespace ClinicSystem.Controllers;

public class ReportsController : Controller

{
    private readonly DrugInventoryPdfService pdfService;
    private readonly ReportPdfService reportPdfService;
    private ClinicDbContext db;
    public ReportsController(ClinicDbContext context, DrugInventoryPdfService pdfService,
        ReportPdfService reportPdfService)
    {
        db = context;
        this.pdfService = pdfService;
        this.reportPdfService = reportPdfService;
    }

    [Authorize(Roles = Roles.Admin)]
    [HttpGet]
    public IActionResult DownloadDrugInventoryPdf()
    {
        var drugs = db.DrugInventoryReports
            .AsNoTracking()
            .OrderBy(d => d.DrugId)
            .ToList();

        var pdf = pdfService.GeneratePdf(drugs);

        return File(
            pdf,
            "application/pdf",
            $"DrugInventoryReport_{DateTime.Now:yyyyMMdd_HHmmss}.pdf"
        );
    }

    private List<ReportType> GetAllowedReportTypes()
    {
        var allowedTypes = new List<ReportType>();

        if (User.IsInRole("Admin"))
        {
            allowedTypes.AddRange(new[]
            {
            ReportType.AppointmentReport,
            ReportType.PrescriptionReport,
            ReportType.DrugInventoryReport
        });
        }

        if (User.IsInRole("Doctor"))
        {
            allowedTypes.AddRange(new[]
            {
            ReportType.AppointmentReport,
            ReportType.PrescriptionReport
        });
        }

        if (User.IsInRole("Patient"))
        {
            allowedTypes.AddRange(new[]
            {
            ReportType.AppointmentReport,
            ReportType.PrescriptionReport
        });
        }

        return allowedTypes.Distinct().ToList();
    }

    private void LoadReportTypes()
    {
        ViewBag.ReportTypes = GetAllowedReportTypes()
            .Select(type => new SelectListItem
            {
                Value = type.ToString(),
                Text = type.ToString()
            })
            .ToList();
    }

    private void ValidateReportFilters(GenerateReportViewModel model, ReportType reportType)
    {
        if (reportType == ReportType.AppointmentReport && !string.IsNullOrEmpty(model.AppointmentStatus)
            && !AppointmentStatus.All.Contains(model.AppointmentStatus))
            ModelState.AddModelError(nameof(model.AppointmentStatus), "Select a valid appointment status.");

        if (!User.IsInRole(Roles.Admin)) return;

        if (reportType == ReportType.AppointmentReport)
        {
            if (model.AppointmentDoctorId != null && !db.Doctors.Any(d => d.DoctorId == model.AppointmentDoctorId))
                ModelState.AddModelError(nameof(model.AppointmentDoctorId), "Select a valid doctor.");
            if (model.AppointmentPatientId != null && !db.Patients.Any(p => p.PatientId == model.AppointmentPatientId))
                ModelState.AddModelError(nameof(model.AppointmentPatientId), "Select a valid patient.");
        }

        if (reportType == ReportType.DrugInventoryReport)
        {
            if (!string.IsNullOrEmpty(model.DrugCategory)
                && (!Enum.TryParse<DrugCategory>(model.DrugCategory, out var category) || !Enum.IsDefined(category)))
                ModelState.AddModelError(nameof(model.DrugCategory), "Select a valid drug category.");
            if (!string.IsNullOrEmpty(model.DrugStockAvailability)
                && model.DrugStockAvailability is not ("InStock" or "LowStock" or "OutOfStock"))
                ModelState.AddModelError(nameof(model.DrugStockAvailability), "Select a valid stock status.");
        }
    }

    private void ReplaceDrugPriceBindingErrors()
    {
        var messages = new Dictionary<string, string>
        {
            [nameof(GenerateReportViewModel.DrugMinPrice)] =
                "Enter a minimum price between RM 0.00 and RM 99,999,999.99.",
            [nameof(GenerateReportViewModel.DrugMaxPrice)] =
                "Enter a maximum price between RM 0.00 and RM 99,999,999.99."
        };

        foreach (var (field, message) in messages)
        {
            if (!ModelState.TryGetValue(field, out var entry)
                || !entry.Errors.Any(error => error.Exception != null
                    || error.ErrorMessage.Contains("not valid", StringComparison.OrdinalIgnoreCase)))
                continue;

            entry.Errors.Clear();
            ModelState.AddModelError(field, message);
        }
    }

    private void LoadReportFilterOptions(GenerateReportViewModel? model = null)
    {
        ViewBag.IsAdmin = User.IsInRole(Roles.Admin);
        ViewBag.IsDoctor = User.IsInRole(Roles.Doctor);
        ViewBag.Doctors = new SelectList(
            db.Doctors.AsNoTracking().OrderBy(d => d.User.FullName)
                .Select(d => new { d.DoctorId, Name = d.User.FullName }).ToList(),
            "DoctorId", "Name", model?.AppointmentDoctorId);
        ViewBag.Patients = new SelectList(
            db.Patients.AsNoTracking().OrderBy(p => p.User.FullName)
                .Select(p => new { p.PatientId, Name = p.User.FullName }).ToList(),
            "PatientId", "Name", model?.AppointmentPatientId);
        ViewBag.AppointmentStatuses = new SelectList(
            AppointmentStatus.All, model?.AppointmentStatus);
        ViewBag.DrugCategories = new SelectList(
            Enum.GetNames<DrugCategory>(), model?.DrugCategory);
        ViewBag.DrugStockAvailability = new SelectList(
            new[] { "InStock", "LowStock", "OutOfStock" }, model?.DrugStockAvailability);
    }

    [Authorize]
    public IActionResult Index()
    {
        LoadReportTypes();
        var model = new ReportViewModel()
        {
            TotalPatients = db.Patients.Count(),

            TotalDoctors = db.Doctors.Count(),

            TotalAppointments = db.Appointments.Count(),

            TotalReports = db.GeneratedReportHistories.Count(r => r.UserId == User.FindFirstValue(ClaimTypes.NameIdentifier))
        };
        return View(model);
    }


    [Authorize]
    [HttpGet]
    public IActionResult Generate()
    {
        LoadReportTypes();
        LoadReportFilterOptions();

        return View(new GenerateReportViewModel());
    }


    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Patient)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Generate(GenerateReportViewModel model)
    {
        ReplaceDrugPriceBindingErrors();
        var allowedTypes = GetAllowedReportTypes();

        if (!Enum.TryParse<ReportType>(
            model.ReportType, true, out var reportType)
            || !Enum.IsDefined(typeof(ReportType), reportType)
            || !allowedTypes.Contains(reportType))
        {
            ModelState.AddModelError(
                nameof(model.ReportType),
                "You are not authorized to generate this report."
            );
        }

        ValidateReportFilters(model, reportType);

        if (!ModelState.IsValid)
        {
            LoadReportTypes();
            LoadReportFilterOptions(model);
            return View(model);
        }

        // Get current logged-in UserId
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        // Save report generation history
        var history = new GeneratedReportHistory
        {
            UserId = userId,
            ReportType = reportType,
            GeneratedDateTime = DateTime.Now,
            StartDate = model.StartDate,
            EndDate = model.EndDate,
            AppointmentDoctorId = User.IsInRole(Roles.Admin) && reportType == ReportType.AppointmentReport ? model.AppointmentDoctorId : null,
            AppointmentPatientId = User.IsInRole(Roles.Admin) && reportType == ReportType.AppointmentReport ? model.AppointmentPatientId : null,
            AppointmentStatus = (User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Doctor)) && reportType == ReportType.AppointmentReport ? model.AppointmentStatus : null,
            DrugCategory = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugCategory : null,
            DrugMinPrice = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugMinPrice : null,
            DrugMaxPrice = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugMaxPrice : null,
            DrugMedicalUses = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugMedicalUses : null,
            DrugStockAvailability = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugStockAvailability : null
        };

        string? patientId = null;
        if (User.IsInRole(Roles.Patient))
        {
            patientId = db.Patients.AsNoTracking()
                .Where(p => p.UserId == userId)
                .Select(p => (string?)p.PatientId)
                .FirstOrDefault();
            if (patientId == null) return NotFound("Patient record not found.");
        }

        string? doctorId = null;
        if (User.IsInRole(Roles.Doctor))
        {
            doctorId = db.Doctors.AsNoTracking()
                .Where(d => d.UserId == userId)
                .Select(d => (string?)d.DoctorId)
                .FirstOrDefault();
            if (doctorId == null) return NotFound("Doctor record not found.");
        }

        if (BuildReportRows(history, patientId, doctorId).Count <= 1)
        {
            ModelState.AddModelError(string.Empty,
                "No records match the selected report period and filters. Adjust your dates or filters and try again.");
            LoadReportTypes();
            LoadReportFilterOptions(model);
            return View(model);
        }

        db.GeneratedReportHistories.Add(history);
        db.SaveChanges();

        // Show the new report right away; it is also kept in History
        TempData["Success"] = "Report created. It is also saved in your report history.";
        return RedirectToAction(nameof(ViewReport), new { id = history.ReportId });
    }

    public IActionResult Download()
    {

        return View();
    }


    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Patient)]
    public IActionResult History()
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        var reports = db.GeneratedReportHistories
            .AsNoTracking()
            .Where(r => r.UserId == userId)
            .OrderByDescending(r => r.GeneratedDateTime)
            .ToList();

        return View(reports);
    }


    // Appointment Report
    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Patient)]
    [HttpGet]
    public IActionResult Appointment(DateTime? startDate, DateTime? endDate)
    {
        var reports = db.AppointmentReports
            .AsNoTracking();

        if (startDate.HasValue)
        {
            var start = DateOnly.FromDateTime(startDate.Value.Date);
            reports = reports.Where(a => a.AppointmentDate >= start);
        }

        if (endDate.HasValue)
        {
            var end = DateOnly.FromDateTime(endDate.Value.Date);
            reports = reports.Where(a => a.AppointmentDate <= end);
        }

        // Admin and Doctor can view all appointment records
        if (User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Doctor))
        {
            return View(reports
                .OrderBy(a => a.AppointmentDate)
                .ThenBy(a => a.StartTime)
                .ToList());
        }

        // Patient can only view their own appointment records
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        var patient = db.Patients
            .AsNoTracking()
            .FirstOrDefault(p => p.UserId == userId);

        if (patient == null)
        {
            return NotFound("Patient record not found.");
        }

        var patientReports = reports
            .Where(a => a.PatientId == patient.PatientId)
            .OrderBy(a => a.AppointmentDate)
            .ThenBy(a => a.StartTime)
            .ToList();

        return View(patientReports);
    }

    // Consultation Report
    public IActionResult Consultation()
    {
        return View();
    }

    // Medical Visit Report
    public IActionResult MedicalVisit()
    {
        return View();
    }

    // Prescription Report
    public IActionResult Prescription()
    {
        return View();
    }

    // Patient Medical History Report
    public IActionResult PatientMedicalHistory()
    {
        return View();
    }

    // Drug Inventory Report
    public IActionResult DrugInventory()
    {
        var drugs = db.DrugInventoryReports
            .AsNoTracking()
            .ToList();

        return View(drugs);
    }

    // Clinic Overall Performance Report
    public IActionResult ClinicOverallPerformance()
    {
        return View();
    }


    [Authorize]
    [HttpGet]
    public IActionResult Edit(string id)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        var report = db.GeneratedReportHistories
            .AsNoTracking()
            .FirstOrDefault(r => r.ReportId == id && r.UserId == userId);

        if (report == null) return NotFound();

        LoadReportTypes();
        ViewBag.ReportId = id;
        var model = new GenerateReportViewModel
        {
            ReportType = report.ReportType.ToString(),
            StartDate = report.StartDate,
            EndDate = report.EndDate,
            AppointmentDoctorId = report.AppointmentDoctorId,
            AppointmentPatientId = report.AppointmentPatientId,
            AppointmentStatus = report.AppointmentStatus,
            DrugCategory = report.DrugCategory,
            DrugMinPrice = report.DrugMinPrice,
            DrugMaxPrice = report.DrugMaxPrice,
            DrugMedicalUses = report.DrugMedicalUses,
            DrugStockAvailability = report.DrugStockAvailability
        };
        LoadReportFilterOptions(model);

        return View(model);
    }

    [Authorize]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult Edit(string id, GenerateReportViewModel model)
    {
        ReplaceDrugPriceBindingErrors();
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        var report = db.GeneratedReportHistories
            .FirstOrDefault(r => r.ReportId == id && r.UserId == userId);

        if (report == null) return NotFound();

        var allowedTypes = GetAllowedReportTypes();
        if (!Enum.TryParse<ReportType>(model.ReportType, true, out var reportType)
            || !Enum.IsDefined(typeof(ReportType), reportType)
            || !allowedTypes.Contains(reportType))
        {
            ModelState.AddModelError(nameof(model.ReportType), "You are not authorized to use this report type.");
        }

        ValidateReportFilters(model, reportType);

        if (!ModelState.IsValid)
        {
            LoadReportTypes();
            LoadReportFilterOptions(model);
            ViewBag.ReportId = id;
            return View(model);
        }

        report.ReportType = reportType;
        report.StartDate = model.StartDate;
        report.EndDate = model.EndDate;
        report.AppointmentDoctorId = User.IsInRole(Roles.Admin) && reportType == ReportType.AppointmentReport ? model.AppointmentDoctorId : null;
        report.AppointmentPatientId = User.IsInRole(Roles.Admin) && reportType == ReportType.AppointmentReport ? model.AppointmentPatientId : null;
        report.AppointmentStatus = (User.IsInRole(Roles.Admin) || User.IsInRole(Roles.Doctor)) && reportType == ReportType.AppointmentReport ? model.AppointmentStatus : null;
        report.DrugCategory = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugCategory : null;
        report.DrugMinPrice = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugMinPrice : null;
        report.DrugMaxPrice = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugMaxPrice : null;
        report.DrugMedicalUses = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugMedicalUses : null;
        report.DrugStockAvailability = User.IsInRole(Roles.Admin) && reportType == ReportType.DrugInventoryReport ? model.DrugStockAvailability : null;
        report.GeneratedDateTime = DateTime.Now;

        db.SaveChanges();
        TempData["Success"] = "Report history updated successfully.";
        return RedirectToAction(nameof(History));
    }

    [Authorize]
    [HttpGet]
    public IActionResult Delete(string id)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        var report = db.GeneratedReportHistories
            .AsNoTracking()
            .FirstOrDefault(r => r.ReportId == id && r.UserId == userId);

        if (report == null) return NotFound();
        return View(report);
    }

    [Authorize]
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteConfirmed(string id)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        var report = db.GeneratedReportHistories
            .FirstOrDefault(r => r.ReportId == id && r.UserId == userId);

        if (report == null) return NotFound();

        db.GeneratedReportHistories.Remove(report);
        db.SaveChanges();
        TempData["Success"] = "Report history deleted successfully.";
        return RedirectToAction(nameof(History));
    }

    [Authorize]
    [HttpGet]
    public IActionResult ViewReport(string id)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        var report = db.GeneratedReportHistories
            .AsNoTracking()
            .FirstOrDefault(r => r.ReportId == id && r.UserId == userId);

        if (report == null) return NotFound();

        string? patientId = null;
        if (User.IsInRole(Roles.Patient))
        {
            patientId = db.Patients.AsNoTracking()
                .Where(p => p.UserId == userId)
                .Select(p => (string?)p.PatientId)
                .FirstOrDefault();

            if (patientId == null) return NotFound("Patient record not found.");
        }

        string? doctorId = null;
        if (User.IsInRole(Roles.Doctor))
        {
            doctorId = db.Doctors.AsNoTracking()
                .Where(d => d.UserId == userId)
                .Select(d => (string?)d.DoctorId)
                .FirstOrDefault();

            if (doctorId == null) return NotFound("Doctor record not found.");
        }

        return View("Generated", new GeneratedReportViewModel
        {
            ReportId = report.ReportId,
            ReportType = report.ReportType,
            StartDate = report.StartDate,
            EndDate = report.EndDate,
            GeneratedDateTime = report.GeneratedDateTime,
            Details = BuildReportDetails(report),
            Rows = BuildReportRows(report, patientId, doctorId)
        });
    }

    private List<string> BuildReportDetails(GeneratedReportHistory report)
    {
        var details = new List<string> { $"Report reference: {report.ReportId}" };

        if (!string.IsNullOrWhiteSpace(report.AppointmentDoctorId))
        {
            var doctorName = db.Doctors.AsNoTracking()
                .Where(d => d.DoctorId == report.AppointmentDoctorId)
                .Select(d => d.User.FullName)
                .FirstOrDefault();
            details.Add($"Doctor: {doctorName ?? report.AppointmentDoctorId}");
        }

        if (!string.IsNullOrWhiteSpace(report.AppointmentPatientId))
        {
            var patientName = db.Patients.AsNoTracking()
                .Where(p => p.PatientId == report.AppointmentPatientId)
                .Select(p => p.User.FullName)
                .FirstOrDefault();
            details.Add($"Patient: {patientName ?? report.AppointmentPatientId}");
        }

        if (!string.IsNullOrWhiteSpace(report.AppointmentStatus))
            details.Add($"Appointment status: {Ui.Humanize(report.AppointmentStatus)}");
        if (!string.IsNullOrWhiteSpace(report.DrugCategory))
            details.Add($"Drug category: {Ui.Humanize(report.DrugCategory)}");
        if (report.DrugMinPrice.HasValue)
            details.Add($"Minimum drug price: RM {report.DrugMinPrice.Value:N2}");
        if (report.DrugMaxPrice.HasValue)
            details.Add($"Maximum drug price: RM {report.DrugMaxPrice.Value:N2}");
        if (!string.IsNullOrWhiteSpace(report.DrugMedicalUses))
            details.Add($"Medical use: {report.DrugMedicalUses}");
        if (!string.IsNullOrWhiteSpace(report.DrugStockAvailability))
            details.Add($"Stock availability: {Ui.Humanize(report.DrugStockAvailability)}");

        if (details.Count == 1)
            details.Add("Filters: None");

        return details;
    }

    [Authorize]
    [HttpGet]
    public IActionResult Download(string id, bool preview = false)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        var report = db.GeneratedReportHistories
            .AsNoTracking()
            .FirstOrDefault(r => r.ReportId == id && r.UserId == userId);

        if (report == null) return NotFound();

        string? patientId = null;
        if (User.IsInRole(Roles.Patient))
        {
            patientId = db.Patients.AsNoTracking()
                .Where(p => p.UserId == userId)
                .Select(p => (string?)p.PatientId)
                .FirstOrDefault();

            if (patientId == null) return NotFound("Patient record not found.");
        }

        string? doctorId = null;
        if (User.IsInRole(Roles.Doctor))
        {
            doctorId = db.Doctors.AsNoTracking()
                .Where(d => d.UserId == userId)
                .Select(d => (string?)d.DoctorId)
                .FirstOrDefault();

            if (doctorId == null) return NotFound("Doctor record not found.");
        }

        var rows = BuildReportRows(report, patientId, doctorId);
        if (rows.Count <= 1)
            return BadRequest("No records match this report's filters, so there is nothing to download.");

        var pdf = reportPdfService.GeneratePdf(
            ReportInfo.Name(report.ReportType.ToString()), rows, report.StartDate.Date, report.EndDate.Date,
            BuildReportDetails(report), report.GeneratedDateTime);
        var fileName = $"{report.ReportType}_{report.ReportId}.pdf";
        if (preview)
        {
            Response.Headers["Content-Disposition"] = $"inline; filename=\"{fileName}\"";
            return File(pdf, "application/pdf");
        }

        return File(pdf, "application/pdf", fileName);
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Patient)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DownloadSelected(List<string> ids)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        ids = ids.Distinct().ToList();
        if (ids.Count == 0)
        {
            TempData["Error"] = "Select at least one report to download.";
            return RedirectToAction(nameof(History));
        }

        var reports = db.GeneratedReportHistories.AsNoTracking()
            .Where(r => ids.Contains(r.ReportId) && r.UserId == userId)
            .ToList();
        if (reports.Count != ids.Count) return NotFound();

        var patientId = User.IsInRole(Roles.Patient)
            ? db.Patients.Where(p => p.UserId == userId).Select(p => (string?)p.PatientId).FirstOrDefault()
            : null;
        if (User.IsInRole(Roles.Patient) && patientId == null)
            return NotFound("Patient record not found.");

        var doctorId = User.IsInRole(Roles.Doctor)
            ? db.Doctors.Where(d => d.UserId == userId).Select(d => (string?)d.DoctorId).FirstOrDefault()
            : null;
        if (User.IsInRole(Roles.Doctor) && doctorId == null)
            return NotFound("Doctor record not found.");

        using var archiveStream = new MemoryStream();
        using (var archive = new ZipArchive(archiveStream, ZipArchiveMode.Create, leaveOpen: true))
        {
            foreach (var report in reports)
            {
                var rows = BuildReportRows(report, patientId, doctorId);
                if (rows.Count <= 1)
                    return BadRequest($"Report {report.ReportId} has no matching records and cannot be downloaded.");

                var pdf = reportPdfService.GeneratePdf(
                    ReportInfo.Name(report.ReportType.ToString()), rows, report.StartDate.Date, report.EndDate.Date,
                    BuildReportDetails(report), report.GeneratedDateTime);
                var entry = archive.CreateEntry(
                    $"{report.ReportType}_{report.ReportId}.pdf", CompressionLevel.Fastest);
                using var entryStream = entry.Open();
                entryStream.Write(pdf, 0, pdf.Length);
            }
        }

        return File(archiveStream.ToArray(), "application/zip",
            $"Reports_{DateTime.Now:yyyyMMdd_HHmmss}.zip");
    }

    [Authorize(Roles = Roles.Admin + "," + Roles.Doctor + "," + Roles.Patient)]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public IActionResult DeleteSelected(List<string> ids)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);
        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        ids = ids.Distinct().ToList();
        if (ids.Count == 0)
        {
            TempData["Error"] = "Select at least one report to delete.";
            return RedirectToAction(nameof(History));
        }

        var reports = db.GeneratedReportHistories
            .Where(r => ids.Contains(r.ReportId) && r.UserId == userId)
            .ToList();
        if (reports.Count != ids.Count) return NotFound();

        db.GeneratedReportHistories.RemoveRange(reports);
        db.SaveChanges();
        TempData["Success"] = $"Deleted {reports.Count} report(s).";
        return RedirectToAction(nameof(History));
    }

    private List<IReadOnlyList<string>> BuildReportRows(GeneratedReportHistory report, string? patientId, string? doctorId)
    {
        var start = report.StartDate.Date;
        var endExclusive = report.EndDate.Date.AddDays(1);
        var rows = new List<IReadOnlyList<string>>();

        switch (report.ReportType)
        {
            case ReportType.AppointmentReport:
            {
                var query = db.AppointmentReports.AsNoTracking()
                    .Where(a => a.AppointmentDate >= DateOnly.FromDateTime(start)
                             && a.AppointmentDate < DateOnly.FromDateTime(endExclusive));
                var selectedPatientId = patientId ?? report.AppointmentPatientId;
                var selectedDoctorId = doctorId ?? report.AppointmentDoctorId;
                if (selectedPatientId != null) query = query.Where(a => a.PatientId == selectedPatientId);
                if (selectedDoctorId != null) query = query.Where(a => a.DoctorId == selectedDoctorId);
                if (!string.IsNullOrEmpty(report.AppointmentStatus)) query = query.Where(a => a.Status == report.AppointmentStatus);
                rows.Add(new[] { "Appointment ID", "Appointment Date", "Start Time", "Patient", "Doctor", "Specialisation", "Status" });
                foreach (var a in query.OrderBy(a => a.AppointmentDate).ThenBy(a => a.StartTime))
                    rows.Add(new[] { a.AppointmentId.ToString(), a.AppointmentDate.ToString("dd/MM/yyyy"), a.StartTime.ToString("HH:mm"), a.PatientName, a.DoctorName, a.Specialisation, a.Status });
                break;
            }
            case ReportType.DrugInventoryReport:
            {
                var query = db.DrugInventoryReports.AsNoTracking()
                    .Where(d => d.AddedDate >= start && d.AddedDate < endExclusive);
                if (!string.IsNullOrEmpty(report.DrugCategory)
                    && Enum.TryParse<DrugCategory>(report.DrugCategory, out var category))
                    query = query.Where(d => d.DrugCategory == category);
                if (report.DrugMinPrice.HasValue) query = query.Where(d => d.UnitPrice >= report.DrugMinPrice.Value);
                if (report.DrugMaxPrice.HasValue) query = query.Where(d => d.UnitPrice <= report.DrugMaxPrice.Value);
                if (!string.IsNullOrWhiteSpace(report.DrugMedicalUses)) query = query.Where(d => d.MedicalUses.Contains(report.DrugMedicalUses));
                if (report.DrugStockAvailability == "InStock") query = query.Where(d => d.StockStatus == StockStatus.InStock);
                if (report.DrugStockAvailability == "LowStock") query = query.Where(d => d.StockStatus == StockStatus.LowStock);
                if (report.DrugStockAvailability == "OutOfStock") query = query.Where(d => d.StockStatus == StockStatus.OutOfStock);
                rows.Add(new[] { "Drug ID", "Drug Name", "Category", "Medical Uses", "Unit Price", "Stock", "Minimum Stock", "Status", "Added Date" });
                foreach (var d in query.OrderBy(d => d.DrugId))
                    rows.Add(new[] { d.DrugId, d.DrugName, d.DrugCategory.ToString(), d.MedicalUses, $"RM {d.UnitPrice:N2}", d.StockQuantity.ToString(), d.MinStockLevel.ToString(), d.StockStatus.ToString(), d.AddedDate.ToString("dd/MM/yyyy") });
                break;
            }
            case ReportType.ConsultationReport:
            {
                var query = db.MedicalVisits.AsNoTracking()
                    .Include(v => v.Patient).ThenInclude(p => p!.User)
                    .Include(v => v.Doctor).ThenInclude(d => d!.User)
                    .Where(v => v.VisitDate >= start && v.VisitDate < endExclusive && !v.IsDeleted);
                if (patientId != null) query = query.Where(v => v.PatientId == patientId);
                if (doctorId != null) query = query.Where(v => v.DoctorId == doctorId);
                rows.Add(new[] { "Visit ID", "Visit Date", "Patient", "Doctor", "Symptoms", "Diagnosis", "Treatment", "Notes" });
                foreach (var v in query.OrderBy(v => v.VisitDate))
                    rows.Add(new[] { v.VisitId.ToString(), v.VisitDate.ToString("dd/MM/yyyy HH:mm"), v.Patient?.User?.FullName ?? "", v.Doctor?.User?.FullName ?? "", v.Symptoms ?? "", v.Diagnosis ?? "", v.Treatment ?? "", v.Notes ?? "" });
                break;
            }
            case ReportType.PrescriptionReport:
            {
                var query = db.Prescriptions.AsNoTracking()
                    .Include(p => p.Drug)
                    .Include(p => p.Visit).ThenInclude(v => v!.Patient).ThenInclude(p => p!.User)
                    .Where(p => p.Visit != null && p.Visit.VisitDate >= start && p.Visit.VisitDate < endExclusive);
                if (patientId != null) query = query.Where(p => p.Visit!.PatientId == patientId);
                if (doctorId != null) query = query.Where(p => p.Visit!.DoctorId == doctorId);
                rows.Add(new[] { "Prescription ID", "Visit Date", "Patient", "Drug", "Dosage", "Frequency", "Duration (Days)", "Quantity", "Instructions" });
                foreach (var p in query.OrderBy(p => p.Visit!.VisitDate))
                    rows.Add(new[] { p.PrescriptionId.ToString(), p.Visit!.VisitDate.ToString("dd/MM/yyyy"), p.Visit.Patient?.User?.FullName ?? "", p.Drug?.DrugName ?? "", p.Dosage, p.Frequency, p.DurationDays?.ToString() ?? "", p.Quantity.ToString(), p.Instructions ?? "" });
                break;
            }
            case ReportType.AppointmentSummaryReport:
            {
                var query = db.Appointments.AsNoTracking()
                    .Where(a => a.AppointmentDate >= DateOnly.FromDateTime(start)
                             && a.AppointmentDate < DateOnly.FromDateTime(endExclusive));
                if (patientId != null) query = query.Where(a => a.PatientId == patientId);
                rows.Add(new[] { "Status", "Appointment Count" });
                foreach (var status in query.GroupBy(a => a.Status).Select(g => new { Status = g.Key, Count = g.Count() }).OrderBy(g => g.Status))
                    rows.Add(new[] { status.Status, status.Count.ToString() });
                break;
            }
            default:
                rows.Add(new[] { "Report Type", "Generated Date", "Start Date", "End Date" });
                rows.Add(new[] { report.ReportType.ToString(), report.GeneratedDateTime.ToString("dd/MM/yyyy HH:mm"), start.ToString("dd/MM/yyyy"), report.EndDate.ToString("dd/MM/yyyy") });
                break;
        }

        return rows;
    }

    [Authorize]
    [HttpGet]
    public IActionResult Details(string id)
    {
        var userIdValue = User.FindFirstValue(ClaimTypes.NameIdentifier);

        if (string.IsNullOrWhiteSpace(userIdValue)) return Unauthorized();
        var userId = userIdValue;

        var report = db.GeneratedReportHistories
            .AsNoTracking()
            .FirstOrDefault(r => r.ReportId == id && r.UserId == userId);

        if (report == null)
        {
            return NotFound();
        }

        return View(report);
    }


}