using ClinicSystem.Models.Entities;

namespace ClinicSystem.Models.ViewModels;

public class GeneratedReportViewModel
{
    public string ReportId { get; set; } = "";
    public ReportType ReportType { get; set; }
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public DateTime GeneratedDateTime { get; set; }
    public List<string> Details { get; set; } = new();
    public List<IReadOnlyList<string>> Rows { get; set; } = new();
}
