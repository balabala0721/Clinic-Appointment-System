using System.Net;
using System.Net.Mail;
using System.Net.Http.Json;
using ClinicSystem.Config;
using ClinicSystem.Models.Entities;

namespace ClinicSystem.Services;

public interface IPaymentReceiptEmailSender
{
    Task<bool> SendAsync(string recipient, string patientName, Payment payment, Invoice invoice, byte[] pdfReceipt);

    /// <summary>Reason the last SendAsync call failed (null if it succeeded). Shown on screen in Development only.</summary>
    string? LastError { get; }
}

public sealed class PaymentReceiptEmailSender(
    HttpClient httpClient,
    IConfiguration configuration,
    ILogger<PaymentReceiptEmailSender> logger) : IPaymentReceiptEmailSender
{
    public string? LastError => null;

    public async Task<bool> SendAsync(string recipient, string patientName, Payment payment, Invoice invoice, byte[] pdfReceipt)
    {
        var settings = configuration.GetSection("ReceiptEmail");
        var apiKey = settings["BrevoApiKey"];
        var fromAddress = settings["FromAddress"];
        if (string.IsNullOrWhiteSpace(apiKey) || string.IsNullOrWhiteSpace(fromAddress))
        {
            logger.LogWarning("Payment receipt email was not sent because the Brevo API key or sender address is not configured.");
            return false;
        }

        try
        {
            _ = new MailAddress(fromAddress);
            _ = new MailAddress(recipient);

            var receiptNo = payment.ReceiptNo ?? "receipt";
            var payload = new
            {
                sender = new { name = settings["FromName"] ?? ClinicInfo.Name, email = fromAddress },
                to = new[] { new { email = recipient, name = patientName } },
                subject = $"Payment receipt {receiptNo}",
                htmlContent = $"""
                    <html><body style="font-family:Arial,sans-serif;color:#1d2733">
                    <h2>{WebUtility.HtmlEncode(ClinicInfo.Name)} payment receipt</h2>
                    <p>Dear {WebUtility.HtmlEncode(patientName)},</p>
                    <p>Your payment has been recorded successfully. Receipt details:</p>
                    <table style="border-collapse:collapse">
                    <tr><td style="padding:6px 16px 6px 0"><strong>Receipt</strong></td><td>{WebUtility.HtmlEncode(receiptNo)}</td></tr>
                    <tr><td style="padding:6px 16px 6px 0"><strong>Invoice</strong></td><td>{WebUtility.HtmlEncode(invoice.InvoiceNo)}</td></tr>
                    <tr><td style="padding:6px 16px 6px 0"><strong>Amount</strong></td><td>RM {payment.Amount:N2}</td></tr>
                    <tr><td style="padding:6px 16px 6px 0"><strong>Payment method</strong></td><td>{WebUtility.HtmlEncode(payment.PaymentMethod)}</td></tr>
                    <tr><td style="padding:6px 16px 6px 0"><strong>Payment date</strong></td><td>{(payment.PaidAt is { } paidAt ? ClinicClock.FromUtc(paidAt).ToString("dd/MM/yyyy HH:mm") : null) ?? "-"}</td></tr>
                    <tr><td style="padding:6px 16px 6px 0"><strong>Transaction reference</strong></td><td>{WebUtility.HtmlEncode(payment.TransactionRef ?? "-")}</td></tr>
                    </table>
                    <p>You can also view or print this receipt from My Payment History.</p>
                    </body></html>
                    """,
                attachment = new[]
                {
                    new { name = $"{receiptNo}.pdf", content = Convert.ToBase64String(pdfReceipt) }
                }
            };

            using var request = new HttpRequestMessage(HttpMethod.Post, "smtp/email");
            request.Headers.TryAddWithoutValidation("api-key", apiKey);
            request.Content = JsonContent.Create(payload);

            using var response = await httpClient.SendAsync(request);
            if (response.IsSuccessStatusCode)
                return true;

            logger.LogWarning("Brevo rejected the payment receipt email with status code {StatusCode}.", (int)response.StatusCode);
            return false;
        }
        catch (HttpRequestException exception)
        {
            logger.LogWarning(exception, "The Brevo API could not be reached to send a payment receipt email.");
            return false;
        }
        catch (TaskCanceledException exception)
        {
            logger.LogWarning(exception, "The Brevo API request timed out while sending a payment receipt email.");
            return false;
        }
        catch (FormatException exception)
        {
            logger.LogWarning(exception, "Payment receipt email has an invalid sender or recipient address.");
            return false;
        }
    }
}
