using ClinicSystem.Config;
using ClinicSystem.Models.Entities;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ClinicSystem.Services;

public sealed class PaymentReceiptPdfService
{
    public byte[] Generate(Payment payment, Invoice invoice, string patientName)
    {
        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(36);

                page.Header().Column(column =>
                {
                    column.Item().Text(ClinicInfo.Name).FontSize(18).Bold();
                    column.Item().Text(ClinicInfo.Address).FontSize(9).FontColor(Colors.Grey.Darken1);
                    column.Item().PaddingTop(20).Text("PAYMENT RECEIPT").FontSize(16).Bold();
                });

                page.Content().PaddingVertical(24).Column(column =>
                {
                    column.Spacing(10);
                    column.Item().Text($"Patient: {patientName}");
                    column.Item().Text($"Receipt number: {payment.ReceiptNo ?? "-"}");
                    column.Item().Text($"Invoice number: {invoice.InvoiceNo}");
                    column.Item().Text($"Payment date: {payment.PaidAt?.ToLocalTime().ToString("dd/MM/yyyy HH:mm") ?? "-"}");
                    column.Item().Text($"Payment method: {payment.PaymentMethod}");
                    column.Item().Text($"Transaction reference: {payment.TransactionRef ?? "-"}");
                    column.Item().PaddingTop(12).BorderTop(1).BorderColor(Colors.Grey.Lighten2)
                        .AlignRight().Text($"Amount paid: RM {payment.Amount:N2}").FontSize(16).Bold();
                    column.Item().PaddingTop(20).Text($"Thank you for choosing {ClinicInfo.Name}.");
                });

                page.Footer().AlignCenter().Text($"{ClinicInfo.Name} | {ClinicInfo.Phone}").FontSize(9)
                    .FontColor(Colors.Grey.Darken1);
            });
        }).GeneratePdf();
    }
}
