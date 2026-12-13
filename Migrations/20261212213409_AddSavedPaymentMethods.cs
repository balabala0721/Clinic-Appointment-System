using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace ClinicSystem.Migrations;

/// <inheritdoc />
public partial class _20261212213409_AddSavedPaymentMethods : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "SavedPaymentMethods",
            columns: table => new
            {
                SavedPaymentMethodId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                PatientId = table.Column<string>(type: "nvarchar(16)", maxLength: 16, nullable: false),
                PaymentMethodId = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                CardBrand = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                LastFour = table.Column<string>(type: "nvarchar(4)", maxLength: 4, nullable: false),
                ExpiryMonth = table.Column<int>(type: "int", nullable: false),
                ExpiryYear = table.Column<int>(type: "int", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_SavedPaymentMethods", x => x.SavedPaymentMethodId);
                table.CheckConstraint("CK_SavedPaymentMethods_Brand", "[CardBrand] IN ('Visa','Mastercard')");
                table.CheckConstraint("CK_SavedPaymentMethods_ExpiryMonth", "[ExpiryMonth] BETWEEN 1 AND 12");
                table.CheckConstraint("CK_SavedPaymentMethods_LastFour", "LEN([LastFour]) = 4 AND [LastFour] NOT LIKE '%[^0-9]%'");
                table.ForeignKey(
                    name: "FK_SavedPaymentMethods_Patients_PatientId",
                    column: x => x.PatientId,
                    principalTable: "Patients",
                    principalColumn: "PatientId",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "IX_SavedPaymentMethods_PaymentMethodId",
            table: "SavedPaymentMethods",
            column: "PaymentMethodId",
            unique: true);

        migrationBuilder.CreateIndex(
            name: "UX_SavedPaymentMethods_DemoCard",
            table: "SavedPaymentMethods",
            columns: new[] { "PatientId", "CardBrand", "LastFour", "ExpiryMonth", "ExpiryYear" },
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "SavedPaymentMethods");
    }
}
