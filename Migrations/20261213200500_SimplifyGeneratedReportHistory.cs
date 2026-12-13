using ClinicSystem.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicSystem.Migrations;

[DbContext(typeof(ClinicDbContext))]
[Migration("20261213200500_SimplifyGeneratedReportHistory")]
public partial class SimplifyGeneratedReportHistory : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "AppointmentDoctorId",
            table: "GeneratedReportHistories");

        migrationBuilder.DropColumn(
            name: "AppointmentPatientId",
            table: "GeneratedReportHistories");

        migrationBuilder.DropColumn(
            name: "AppointmentStatus",
            table: "GeneratedReportHistories");

        migrationBuilder.DropColumn(
            name: "DrugCategory",
            table: "GeneratedReportHistories");

        migrationBuilder.DropColumn(
            name: "DrugMaxPrice",
            table: "GeneratedReportHistories");

        migrationBuilder.DropColumn(
            name: "DrugMinPrice",
            table: "GeneratedReportHistories");

        migrationBuilder.DropColumn(
            name: "DrugStockAvailability",
            table: "GeneratedReportHistories");

        migrationBuilder.AddColumn<string>(
            name: "FilterJson",
            table: "GeneratedReportHistories",
            type: "nvarchar(max)",
            nullable: true);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "FilterJson",
            table: "GeneratedReportHistories");

        migrationBuilder.AddColumn<string>(
            name: "AppointmentDoctorId",
            table: "GeneratedReportHistories",
            type: "nvarchar(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AppointmentPatientId",
            table: "GeneratedReportHistories",
            type: "nvarchar(16)",
            maxLength: 16,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "AppointmentStatus",
            table: "GeneratedReportHistories",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "DrugCategory",
            table: "GeneratedReportHistories",
            type: "nvarchar(max)",
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "DrugMaxPrice",
            table: "GeneratedReportHistories",
            type: "decimal(10,2)",
            precision: 10,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<decimal>(
            name: "DrugMinPrice",
            table: "GeneratedReportHistories",
            type: "decimal(10,2)",
            precision: 10,
            scale: 2,
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "DrugStockAvailability",
            table: "GeneratedReportHistories",
            type: "nvarchar(max)",
            nullable: true);
    }
}
