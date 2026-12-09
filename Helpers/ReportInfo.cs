using ClinicSystem.Models.Entities;

namespace ClinicSystem.Helpers;

/// <summary>
/// What each report type contains, in plain words, plus an icon - shown on the Reports pages so
/// people can pick a report without knowing its code name. Keep in step with
/// ReportsController.BuildReportRows.
/// </summary>
public static class ReportInfo
{
    public static string Name(ReportType type) => Ui.Humanize(type.ToString());
    public static string Name(string? type) => Enum.TryParse<ReportType>(type, out var t) ? Name(t) : Ui.Humanize(type);

    public static string Description(ReportType type) => type switch
    {
        ReportType.AppointmentReport => "Appointments in the period, with patient, doctor and status.",
        ReportType.ConsultationReport => "Visits in the period: symptoms, diagnosis, treatment and notes.",
        ReportType.PrescriptionReport => "Medicines prescribed in the period, with dose and instructions.",
        ReportType.AppointmentSummaryReport => "How many appointments there were of each status.",
        ReportType.DrugInventoryReport => "Drugs added in the period, with price, stock and stock level.",
        _ => ""
    };

    public static string Icon(ReportType type) => type switch
    {
        ReportType.AppointmentReport => "bi-calendar-check",
        ReportType.ConsultationReport => "bi-chat-square-text",
        ReportType.PrescriptionReport => "bi-capsule",
        ReportType.AppointmentSummaryReport => "bi-bar-chart",
        ReportType.DrugInventoryReport => "bi-box-seam",
        _ => "bi-file-earmark-text"
    };

    /// <summary>"01/12/2026 – 31/12/2026", or one date when start and end are the same day.</summary>
    public static string Period(DateTime start, DateTime end) =>
        start.Date == end.Date ? Ui.Date(start) : $"{Ui.Date(start)} – {Ui.Date(end)}";
}
