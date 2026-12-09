
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ClinicSystem.Models.Account;

namespace ClinicSystem.Models.Entities;

public enum ReportType
{
    AppointmentReport = 0,
    ConsultationReport = 1,
    MedicalVisitReport = 2,
    PrescriptionReport = 3,
    PatientMedicalHistoryReport = 4,
    AppointmentSummaryReport = 5,
    DrugInventoryReport = 6,
    ClinicOverallPerformanceReport = 7,
}

public class GeneratedReportHistory
{
    [Key]
    public string ReportId { get; set; } = "";

    public string UserId { get; set; } = "";

    public ReportType ReportType { get; set; }

    public DateTime GeneratedDateTime { get; set; } = DateTime.Now;

    public DateTime StartDate { get; set; } = DateTime.Today;

    public DateTime EndDate { get; set; } = DateTime.Today;

    public string? AppointmentDoctorId { get; set; }

    public string? AppointmentPatientId { get; set; }

    public string? AppointmentStatus { get; set; }

    public string? DrugCategory { get; set; }

    public decimal? DrugMinPrice { get; set; }

    public decimal? DrugMaxPrice { get; set; }

    public string? DrugMedicalUses { get; set; }

    public string? DrugStockAvailability { get; set; }

    [ForeignKey(nameof(UserId))]
    public User User { get; set; } = null!;
}
