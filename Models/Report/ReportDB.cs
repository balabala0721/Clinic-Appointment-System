
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ClinicSystem.Models.Account;

namespace ClinicSystem.Models.Entities;

public enum ReportType
{
    AppointmentReport = 0,
    PrescriptionReport = 3,
    AppointmentSummaryReport = 5,
    DrugInventoryReport = 6,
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

    public string? FilterJson { get; set; }

    [ForeignKey(nameof(UserId))]
    public User User { get; set; } = null!;
}
