using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Migrations;

namespace ClinicSystem.Data;

/// <summary>
/// SQL views for Report Management. EF Core can't generate views from classes,
/// so the InitialCreate migration calls these by hand:
///   Up():   ReportViews.Create(migrationBuilder);   (last line)
///   Down(): ReportViews.Drop(migrationBuilder);     (first line)
/// </summary>
public static class ReportViews
{
    private const string AppointmentReport = """
        CREATE VIEW vw_AppointmentReport AS
        SELECT a.AppointmentId, a.PatientId, a.DoctorId, a.AppointmentDate, a.StartTime, a.Status,
               pu.FullName AS PatientName, du.FullName AS DoctorName, s.Name AS Specialisation
        FROM Appointments a
        JOIN Patients p        ON p.PatientId = a.PatientId
        JOIN Users pu          ON pu.UserId = p.UserId
        JOIN Doctors d         ON d.DoctorId = a.DoctorId
        JOIN Users du          ON du.UserId = d.UserId
        JOIN Specialisations s ON s.SpecialisationId = d.SpecialisationId;
        """;

    private const string PaymentReport = """
        CREATE VIEW vw_PaymentReport AS
        SELECT i.InvoiceNo, i.IssuedAt, i.TotalAmount, i.Status AS InvoiceStatus,
               pay.Amount AS PaidAmount, pay.PaymentMethod, pay.PaidAt, pay.ReceiptNo,
               p.PatientId, pu.FullName AS PatientName
        FROM Invoices i
        JOIN Patients p        ON p.PatientId = i.PatientId
        JOIN Users pu          ON pu.UserId = p.UserId
        LEFT JOIN Payments pay ON pay.InvoiceId = i.InvoiceId
                              AND pay.Status = 'Successful' AND pay.IsDeleted = 0
        WHERE i.IsDeleted = 0;
        """;

    private const string PatientMedicalReport = """
        CREATE VIEW vw_PatientMedicalReport AS
        SELECT v.VisitId, v.PatientId, v.DoctorId, v.VisitDate, du.FullName AS DoctorName,
               v.Diagnosis, v.Treatment, v.FollowUpDate,
               drug.DrugName AS MedicineName, pr.Dosage, pr.Frequency, pr.Quantity, pr.Instructions
        FROM MedicalVisits v
        JOIN Doctors d             ON d.DoctorId = v.DoctorId
        JOIN Users du              ON du.UserId = d.UserId
        LEFT JOIN Prescriptions pr ON pr.VisitId = v.VisitId
        LEFT JOIN Drugs drug       ON drug.DrugID = pr.DrugId
        WHERE v.IsDeleted = 0;
        """;

    private const string DrugInventoryReport = """
        CREATE VIEW vw_DrugInventoryReport AS
        SELECT DrugID AS DrugId, DrugName, DrugCategory, MedicalUses,
               UnitPrice, StockQuantity, MinStockLevel, AddedDate,
               CASE
                   WHEN StockQuantity = 0 THEN 'OutOfStock'
                   WHEN StockQuantity < MinStockLevel THEN 'LowStock'
                   ELSE 'InStock'
               END AS StockStatus
        FROM Drugs
        WHERE IsActive = 1;
        """;

    private static readonly string[] ViewNames =
    {
        "vw_AppointmentReport",
        "vw_PaymentReport",
        "vw_PatientMedicalReport",
        "vw_DrugInventoryReport"
    };

    public static void CreateAppointment(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql(AppointmentReport);
    }

    public static async Task EnsureReportViewsAsync(ClinicDbContext db)
    {
        foreach (var name in ViewNames)
            await db.Database.ExecuteSqlRawAsync($"DROP VIEW IF EXISTS {name};");

        await db.Database.ExecuteSqlRawAsync(AppointmentReport);
        await db.Database.ExecuteSqlRawAsync(PaymentReport);
        await db.Database.ExecuteSqlRawAsync(PatientMedicalReport);
        await db.Database.ExecuteSqlRawAsync(DrugInventoryReport);
    }

    public static void Create(MigrationBuilder migrationBuilder)
    {
        // Each CREATE VIEW must run on its own (SQL Server rule), so one Sql() call per view.
        migrationBuilder.Sql(AppointmentReport);
        migrationBuilder.Sql(PaymentReport);
        migrationBuilder.Sql(PatientMedicalReport);
        migrationBuilder.Sql(DrugInventoryReport);
    }

    public static void Drop(MigrationBuilder migrationBuilder)
    {
        foreach (var name in ViewNames)
            migrationBuilder.Sql($"DROP VIEW IF EXISTS {name};");
    }
}
