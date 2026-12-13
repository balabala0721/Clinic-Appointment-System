using ClinicSystem.Config;
using ClinicSystem.Models.Entities;
using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;

namespace ClinicSystem.Services;

public sealed class PaymentReceiptPdfService
{
    private const string Teal = "#0f766e";
    private const string TealDark = "#115e59";
    private const string TealSoft = "#e3f2f0";
    private const string Ink = "#1d2733";
    private const string Muted = "#56636f";
    private const string Line = "#e1e6ea";

    public byte[] Generate(Payment payment, Invoice invoice, string patientName)
    {
        var paidAt = payment.PaidAt is { } utc
            ? ClinicClock.FromUtc(utc).ToString("dd MMM yyyy, hh:mm tt")
            : "-";
        var method = payment.PaymentMethod switch
        {
            "FPX" => "Online Banking (FPX)",
            "EWallet" => "E-Wallet",
            var other => other
        };

        return Document.Create(document =>
        {
            document.Page(page =>
            {
                page.Size(PageSizes.A4);
                page.Margin(0);
                page.DefaultTextStyle(text => text.FontSize(10).FontColor(Ink));

                // ---- Header band
                page.Header().Background(TealDark).PaddingHorizontal(40).PaddingVertical(28).Row(row =>
                {
                    row.RelativeItem().Column(column =>
                    {
                        column.Item().Text(ClinicInfo.Name).FontSize(22).Bold().FontColor(Colors.White);
                        column.Item().PaddingTop(3).Text(ClinicInfo.Address).FontSize(9).FontColor("#bfe3dd");
                        column.Item().Text($"{ClinicInfo.Phone}  |  {ClinicInfo.Email}").FontSize(9).FontColor("#bfe3dd");
                    });
                    row.AutoItem().AlignMiddle().Background(Colors.White).PaddingVertical(6).PaddingHorizontal(14)
                        .Text("PAID").FontSize(12).Bold().FontColor(Teal);
                });

                page.Content().PaddingHorizontal(40).PaddingVertical(30).Column(column =>
                {
                    column.Spacing(0);

                    column.Item().Text("PAYMENT RECEIPT").FontSize(9).Bold().FontColor(Muted).LetterSpacing(0.12f);
                    column.Item().PaddingTop(2).Text(payment.ReceiptNo ?? "-").FontSize(18).Bold();

                    // ---- Amount card
                    column.Item().PaddingTop(20).Background(TealSoft).Padding(20).Row(row =>
                    {
                        row.RelativeItem().Column(inner =>
                        {
                            inner.Item().Text("Amount paid").FontSize(10).FontColor(Muted);
                            inner.Item().PaddingTop(2).Text($"RM {payment.Amount:N2}").FontSize(28).Bold().FontColor(Teal);
                        });
                        row.AutoItem().AlignBottom().Text(paidAt).FontSize(10).FontColor(Muted);
                    });

                    // ---- Detail rows
                    column.Item().PaddingTop(22).Column(rows =>
                    {
                        void Row(string label, string value)
                        {
                            rows.Item().BorderBottom(0.6f).BorderColor(Line).PaddingVertical(9).Row(r =>
                            {
                                r.ConstantItem(150).Text(label).FontColor(Muted);
                                r.RelativeItem().AlignRight().Text(value).SemiBold();
                            });
                        }

                        Row("Patient", patientName);
                        Row("Invoice number", invoice.InvoiceNo);
                        Row("Payment date", paidAt);
                        Row("Payment method", method);
                        Row("Transaction reference", payment.TransactionRef ?? "-");
                        Row("Status", payment.Status == PaymentStatus.Successful ? "Paid" : payment.Status);
                    });

                    column.Item().PaddingTop(30).AlignCenter()
                        .Text($"Thank you for choosing {ClinicInfo.Name}.").FontSize(11).SemiBold().FontColor(Teal);
                    column.Item().PaddingTop(4).AlignCenter()
                        .Text("We wish you good health.").FontSize(9).FontColor(Muted);
                });

                page.Footer().BorderTop(0.6f).BorderColor(Line).PaddingHorizontal(40).PaddingVertical(14).Row(row =>
                {
                    row.RelativeItem().Text("This is a computer-generated receipt and does not require a signature.")
                        .FontSize(8).FontColor(Muted);
                    row.AutoItem().Text(text =>
                    {
                        text.DefaultTextStyle(style => style.FontSize(8).FontColor(Muted));
                        text.Span("Page ");
                        text.CurrentPageNumber();
                    });
                });
            });
        }).GeneratePdf();
    }
}
