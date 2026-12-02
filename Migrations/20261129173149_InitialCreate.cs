using System;
using ClinicSystem.Data;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicSystem.Migrations;

/// <inheritdoc />
public partial class _20261129173149_InitialCreate : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Drugs",
            columns: table => new
            {
                DrugID = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                DrugName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                DrugCategory = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Description = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                MedicalUses = table.Column<string>(type: "nvarchar(255)", maxLength: 255, nullable: false),
                UnitPrice = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                StockQuantity = table.Column<int>(type: "int", nullable: false),
                MinStockLevel = table.Column<int>(type: "int", nullable: false),
                IsActive = table.Column<bool>(type: "bit", nullable: false),
                AddedDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Drugs", x => x.DrugID);
                table.CheckConstraint("CK_Drugs_Stock", "[StockQuantity] >= 0");
            });

        migrationBuilder.CreateTable(
            name: "Specialisations",
            columns: table => new
            {
                SpecialisationId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Name = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Specialisations", x => x.SpecialisationId);
            });

        migrationBuilder.CreateTable(
            name: "Users",
            columns: table => new
            {
                UserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                FullName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                Email = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                PhoneNo = table.Column<string>(type: "nvarchar(450)", nullable: true),
                PasswordHash = table.Column<string>(type: "nvarchar(256)", maxLength: 256, nullable: false),
                Role = table.Column<string>(type: "nvarchar(max)", nullable: false),
                AccountStatus = table.Column<string>(type: "nvarchar(max)", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                PhotoUrl = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Users", x => x.UserId);
                table.CheckConstraint("CK_Users_Role", "[Role] IN ('Patient','Doctor','Staff','Admin')");
                table.CheckConstraint("CK_Users_Status", "[AccountStatus] IN ('Active','Blocked','Deactivated')");
            });

        migrationBuilder.CreateTable(
            name: "AuditLogs",
            columns: table => new
            {
                AuditId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                UserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                Action = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                TableName = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                RecordId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                OldValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                NewValues = table.Column<string>(type: "nvarchar(max)", nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_AuditLogs", x => x.AuditId);
                table.CheckConstraint("CK_Audit_Action", "[Action] IN ('Create','Update','Delete','Login','Export')");
                table.ForeignKey(
                    name: "FK_AuditLogs_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Doctors",
            columns: table => new
            {
                DoctorId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                UserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Qualifications = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                YearsOfExperience = table.Column<int>(type: "int", nullable: false),
                ConsultationFee = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                Bio = table.Column<string>(type: "nvarchar(max)", nullable: true),
                SpecialisationId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Doctors", x => x.DoctorId);
                table.ForeignKey(
                    name: "FK_Doctors_Specialisations_SpecialisationId",
                    column: x => x.SpecialisationId,
                    principalTable: "Specialisations",
                    principalColumn: "SpecialisationId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Doctors_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "GeneratedReportHistories",
            columns: table => new
            {
                ReportId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                UserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                ReportType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                GeneratedDateTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                StartDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                EndDate = table.Column<DateTime>(type: "datetime2", nullable: false),
                AppointmentDoctorId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                AppointmentPatientId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                AppointmentStatus = table.Column<string>(type: "nvarchar(max)", nullable: true),
                DrugCategory = table.Column<string>(type: "nvarchar(max)", nullable: true),
                DrugMinPrice = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                DrugMaxPrice = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: true),
                DrugMedicalUses = table.Column<string>(type: "nvarchar(max)", nullable: true),
                DrugStockAvailability = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_GeneratedReportHistories", x => x.ReportId);
                table.ForeignKey(
                    name: "FK_GeneratedReportHistories_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Notifications",
            columns: table => new
            {
                NotificationId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                UserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Type = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                Title = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Message = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: false),
                IsRead = table.Column<bool>(type: "bit", nullable: false),
                EmailSent = table.Column<bool>(type: "bit", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Notifications", x => x.NotificationId);
                table.ForeignKey(
                    name: "FK_Notifications_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Patients",
            columns: table => new
            {
                PatientId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                UserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                IdType = table.Column<string>(type: "nvarchar(max)", nullable: false),
                IdNumber = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Gender = table.Column<string>(type: "nvarchar(max)", nullable: false),
                DateOfBirth = table.Column<DateOnly>(type: "date", nullable: true),
                EmergencyContactName = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                EmergencyContactPhone = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                Nationality = table.Column<string>(type: "nvarchar(max)", nullable: false),
                Address = table.Column<string>(type: "nvarchar(max)", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Patients", x => x.PatientId);
                table.CheckConstraint("CK_Patients_Gender", "[Gender] IN ('Male','Female')");
                table.ForeignKey(
                    name: "FK_Patients_Users_UserId",
                    column: x => x.UserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DoctorLeaves",
            columns: table => new
            {
                LeaveId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                DoctorId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                StartDate = table.Column<DateOnly>(type: "date", nullable: false),
                EndDate = table.Column<DateOnly>(type: "date", nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time", nullable: true),
                EndTime = table.Column<TimeOnly>(type: "time", nullable: true),
                Reason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                ReviewedByUserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DoctorLeaves", x => x.LeaveId);
                table.CheckConstraint("CK_Leave_Dates", "[EndDate] >= [StartDate]");
                table.CheckConstraint("CK_Leave_Status", "[Status] IN ('Pending','Approved','Rejected')");
                table.ForeignKey(
                    name: "FK_DoctorLeaves_Doctors_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Doctors",
                    principalColumn: "DoctorId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_DoctorLeaves_Users_ReviewedByUserId",
                    column: x => x.ReviewedByUserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "DoctorSchedules",
            columns: table => new
            {
                ScheduleId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                DoctorId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                DayOfWeek = table.Column<byte>(type: "tinyint", nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                EndTime = table.Column<TimeOnly>(type: "time", nullable: false),
                BreakStart = table.Column<TimeOnly>(type: "time", nullable: true),
                BreakEnd = table.Column<TimeOnly>(type: "time", nullable: true),
                SlotDurationMinutes = table.Column<int>(type: "int", nullable: false),
                EffectiveFrom = table.Column<DateOnly>(type: "date", nullable: false),
                EffectiveTo = table.Column<DateOnly>(type: "date", nullable: true),
                IsActive = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_DoctorSchedules", x => x.ScheduleId);
                table.CheckConstraint("CK_Schedule_Break", "([BreakStart] IS NULL AND [BreakEnd] IS NULL) OR ([BreakStart] >= [StartTime] AND [BreakEnd] <= [EndTime] AND [BreakEnd] > [BreakStart])");
                table.CheckConstraint("CK_Schedule_Day", "[DayOfWeek] BETWEEN 0 AND 6");
                table.CheckConstraint("CK_Schedule_Slot", "[SlotDurationMinutes] > 0");
                table.CheckConstraint("CK_Schedule_Time", "[EndTime] > [StartTime]");
                table.ForeignKey(
                    name: "FK_DoctorSchedules_Doctors_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Doctors",
                    principalColumn: "DoctorId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Appointments",
            columns: table => new
            {
                AppointmentId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                PatientId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                DoctorId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                AppointmentDate = table.Column<DateOnly>(type: "date", nullable: false),
                StartTime = table.Column<TimeOnly>(type: "time", nullable: false),
                EndTime = table.Column<TimeOnly>(type: "time", nullable: false),
                ReasonForVisit = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                CancelReason = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                RescheduledFromId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                BookedByUserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Appointments", x => x.AppointmentId);
                table.CheckConstraint("CK_Appointments_Status", "[Status] IN ('Pending','Confirmed','CheckedIn','Completed','Cancelled','NoShow')");
                table.ForeignKey(
                    name: "FK_Appointments_Appointments_RescheduledFromId",
                    column: x => x.RescheduledFromId,
                    principalTable: "Appointments",
                    principalColumn: "AppointmentId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Doctors_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Doctors",
                    principalColumn: "DoctorId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "PatientId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Appointments_Users_BookedByUserId",
                    column: x => x.BookedByUserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "MedicalVisits",
            columns: table => new
            {
                VisitId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                AppointmentId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                PatientId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                DoctorId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                VisitDate = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                Symptoms = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                Diagnosis = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                Treatment = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                FollowUpDate = table.Column<DateOnly>(type: "date", nullable: true),
                Notes = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                CreatedByUserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_MedicalVisits", x => x.VisitId);
                table.ForeignKey(
                    name: "FK_MedicalVisits_Appointments_AppointmentId",
                    column: x => x.AppointmentId,
                    principalTable: "Appointments",
                    principalColumn: "AppointmentId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MedicalVisits_Doctors_DoctorId",
                    column: x => x.DoctorId,
                    principalTable: "Doctors",
                    principalColumn: "DoctorId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MedicalVisits_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "PatientId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_MedicalVisits_Users_CreatedByUserId",
                    column: x => x.CreatedByUserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Invoices",
            columns: table => new
            {
                InvoiceId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InvoiceNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                VisitId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                PatientId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Subtotal = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                Discount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                TotalAmount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                Currency = table.Column<string>(type: "char(3)", nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                IssuedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Invoices", x => x.InvoiceId);
                table.CheckConstraint("CK_Invoices_Status", "[Status] IN ('Unpaid','PartiallyPaid','Paid','Cancelled')");
                table.ForeignKey(
                    name: "FK_Invoices_MedicalVisits_VisitId",
                    column: x => x.VisitId,
                    principalTable: "MedicalVisits",
                    principalColumn: "VisitId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Invoices_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "PatientId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Prescriptions",
            columns: table => new
            {
                PrescriptionId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                VisitId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                DrugId = table.Column<string>(type: "nvarchar(11)", maxLength: 11, nullable: false),
                Dosage = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                Frequency = table.Column<string>(type: "nvarchar(50)", maxLength: 50, nullable: false),
                DurationDays = table.Column<int>(type: "int", nullable: true),
                Quantity = table.Column<int>(type: "int", nullable: false),
                Instructions = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Prescriptions", x => x.PrescriptionId);
                table.CheckConstraint("CK_Prescriptions_Qty", "[Quantity] > 0");
                table.ForeignKey(
                    name: "FK_Prescriptions_Drugs_DrugId",
                    column: x => x.DrugId,
                    principalTable: "Drugs",
                    principalColumn: "DrugID",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Prescriptions_MedicalVisits_VisitId",
                    column: x => x.VisitId,
                    principalTable: "MedicalVisits",
                    principalColumn: "VisitId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "Payments",
            columns: table => new
            {
                PaymentId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InvoiceId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Amount = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                PaymentMethod = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                TransactionRef = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                ReceiptNo = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                PaidAt = table.Column<DateTime>(type: "datetime2", nullable: true),
                RecordedByUserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                IsDeleted = table.Column<bool>(type: "bit", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Payments", x => x.PaymentId);
                table.CheckConstraint("CK_Payments_Amount", "[Amount] > 0");
                table.CheckConstraint("CK_Payments_Method", "[PaymentMethod] IN ('Cash','Card','FPX','EWallet','Panel')");
                table.CheckConstraint("CK_Payments_Status", "[Status] IN ('Pending','Successful','Failed','Refunded','Cancelled')");
                table.ForeignKey(
                    name: "FK_Payments_Invoices_InvoiceId",
                    column: x => x.InvoiceId,
                    principalTable: "Invoices",
                    principalColumn: "InvoiceId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_Payments_Users_RecordedByUserId",
                    column: x => x.RecordedByUserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "InvoiceItems",
            columns: table => new
            {
                InvoiceItemId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                InvoiceId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                ItemType = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                PrescriptionId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                Description = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Quantity = table.Column<int>(type: "int", nullable: false),
                UnitPrice = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false),
                LineTotal = table.Column<decimal>(type: "decimal(10,2)", precision: 10, scale: 2, nullable: false, computedColumnSql: "[Quantity] * [UnitPrice]", stored: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_InvoiceItems", x => x.InvoiceItemId);
                table.CheckConstraint("CK_InvoiceItems_Type", "[ItemType] IN ('Consultation','Drug','Other')");
                table.ForeignKey(
                    name: "FK_InvoiceItems_Invoices_InvoiceId",
                    column: x => x.InvoiceId,
                    principalTable: "Invoices",
                    principalColumn: "InvoiceId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_InvoiceItems_Prescriptions_PrescriptionId",
                    column: x => x.PrescriptionId,
                    principalTable: "Prescriptions",
                    principalColumn: "PrescriptionId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "PaymentCancellationRequests",
            columns: table => new
            {
                RequestId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                PaymentId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                RequestedBy = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                Reason = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: false),
                Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                ReviewedByUserId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: true),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                ReviewedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_PaymentCancellationRequests", x => x.RequestId);
                table.CheckConstraint("CK_PayCancel_Status", "[Status] IN ('Pending','Approved','Rejected')");
                table.ForeignKey(
                    name: "FK_PaymentCancellationRequests_Payments_PaymentId",
                    column: x => x.PaymentId,
                    principalTable: "Payments",
                    principalColumn: "PaymentId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PaymentCancellationRequests_Users_RequestedBy",
                    column: x => x.RequestedBy,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
                table.ForeignKey(
                    name: "FK_PaymentCancellationRequests_Users_ReviewedByUserId",
                    column: x => x.ReviewedByUserId,
                    principalTable: "Users",
                    principalColumn: "UserId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_BookedByUserId",
            table: "Appointments",
            column: "BookedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_PatientId_AppointmentDate",
            table: "Appointments",
            columns: new[] { "PatientId", "AppointmentDate" });

        migrationBuilder.CreateIndex(
            name: "IX_Appointments_RescheduledFromId",
            table: "Appointments",
            column: "RescheduledFromId");

        migrationBuilder.CreateIndex(
            name: "UX_Appointments_DoctorSlot",
            table: "Appointments",
            columns: new[] { "DoctorId", "AppointmentDate", "StartTime" },
            unique: true,
            filter: "[Status] IN ('Pending','Confirmed','CheckedIn','Completed')");

        migrationBuilder.CreateIndex(
            name: "IX_AuditLogs_UserId",
            table: "AuditLogs",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_DoctorLeaves_DoctorId",
            table: "DoctorLeaves",
            column: "DoctorId");

        migrationBuilder.CreateIndex(
            name: "IX_DoctorLeaves_ReviewedByUserId",
            table: "DoctorLeaves",
            column: "ReviewedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Doctors_SpecialisationId",
            table: "Doctors",
            column: "SpecialisationId");

        migrationBuilder.CreateIndex(
            name: "IX_Doctors_UserId",
            table: "Doctors",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_DoctorSchedules_DoctorId",
            table: "DoctorSchedules",
            column: "DoctorId");

        migrationBuilder.CreateIndex(
            name: "IX_GeneratedReportHistories_UserId",
            table: "GeneratedReportHistories",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_InvoiceItems_InvoiceId",
            table: "InvoiceItems",
            column: "InvoiceId");

        migrationBuilder.CreateIndex(
            name: "IX_InvoiceItems_PrescriptionId",
            table: "InvoiceItems",
            column: "PrescriptionId");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_InvoiceNo",
            table: "Invoices",
            column: "InvoiceNo",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_PatientId",
            table: "Invoices",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_Invoices_VisitId",
            table: "Invoices",
            column: "VisitId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_MedicalVisits_AppointmentId",
            table: "MedicalVisits",
            column: "AppointmentId",
            unique: true,
            filter: "[AppointmentId] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_MedicalVisits_CreatedByUserId",
            table: "MedicalVisits",
            column: "CreatedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_MedicalVisits_DoctorId",
            table: "MedicalVisits",
            column: "DoctorId");

        migrationBuilder.CreateIndex(
            name: "IX_MedicalVisits_PatientId",
            table: "MedicalVisits",
            column: "PatientId");

        migrationBuilder.CreateIndex(
            name: "IX_Notifications_UserId",
            table: "Notifications",
            column: "UserId");

        migrationBuilder.CreateIndex(
            name: "IX_Patients_EmergencyContactPhone",
            table: "Patients",
            column: "EmergencyContactPhone",
            unique: true,
            filter: "[EmergencyContactPhone] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Patients_IdNumber",
            table: "Patients",
            column: "IdNumber",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Patients_UserId",
            table: "Patients",
            column: "UserId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_PaymentCancellationRequests_PaymentId",
            table: "PaymentCancellationRequests",
            column: "PaymentId");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentCancellationRequests_RequestedBy",
            table: "PaymentCancellationRequests",
            column: "RequestedBy");

        migrationBuilder.CreateIndex(
            name: "IX_PaymentCancellationRequests_ReviewedByUserId",
            table: "PaymentCancellationRequests",
            column: "ReviewedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_InvoiceId",
            table: "Payments",
            column: "InvoiceId");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_ReceiptNo",
            table: "Payments",
            column: "ReceiptNo",
            unique: true,
            filter: "[ReceiptNo] IS NOT NULL");

        migrationBuilder.CreateIndex(
            name: "IX_Payments_RecordedByUserId",
            table: "Payments",
            column: "RecordedByUserId");

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_DrugId",
            table: "Prescriptions",
            column: "DrugId");

        migrationBuilder.CreateIndex(
            name: "IX_Prescriptions_VisitId",
            table: "Prescriptions",
            column: "VisitId");

        migrationBuilder.CreateIndex(
            name: "IX_Specialisations_Name",
            table: "Specialisations",
            column: "Name",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_Email",
            table: "Users",
            column: "Email",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "IX_Users_PhoneNo",
            table: "Users",
            column: "PhoneNo",
            unique: true,
            filter: "[PhoneNo] IS NOT NULL");

        ReportViews.Create(migrationBuilder);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        ReportViews.Drop(migrationBuilder);

        migrationBuilder.DropTable(
            name: "AuditLogs");

        migrationBuilder.DropTable(
            name: "DoctorLeaves");

        migrationBuilder.DropTable(
            name: "DoctorSchedules");

        migrationBuilder.DropTable(
            name: "GeneratedReportHistories");

        migrationBuilder.DropTable(
            name: "InvoiceItems");

        migrationBuilder.DropTable(
            name: "Notifications");

        migrationBuilder.DropTable(
            name: "PaymentCancellationRequests");

        migrationBuilder.DropTable(
            name: "Prescriptions");

        migrationBuilder.DropTable(
            name: "Payments");

        migrationBuilder.DropTable(
            name: "Drugs");

        migrationBuilder.DropTable(
            name: "Invoices");

        migrationBuilder.DropTable(
            name: "MedicalVisits");

        migrationBuilder.DropTable(
            name: "Appointments");

        migrationBuilder.DropTable(
            name: "Doctors");

        migrationBuilder.DropTable(
            name: "Patients");

        migrationBuilder.DropTable(
            name: "Specialisations");

        migrationBuilder.DropTable(
            name: "Users");
    }
}
