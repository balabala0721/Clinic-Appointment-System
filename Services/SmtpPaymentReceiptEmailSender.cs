using System.Net;
using System.Net.Mail;
using ClinicSystem.Config;
using ClinicSystem.Models.Entities;

namespace ClinicSystem.Services;

/// <summary>
/// Sends the PDF payment receipt through any SMTP server (Gmail by default).
/// Settings live under "ReceiptEmail" (use user-secrets for the password).
/// </summary>
public sealed class SmtpPaymentReceiptEmailSender(
    IConfiguration configuration,
    ILogger<SmtpPaymentReceiptEmailSender> logger) : IPaymentReceiptEmailSender
{
    public string? LastError { get; private set; }

    public async Task<bool> SendAsync(string recipient, string patientName, Payment payment, Invoice invoice, byte[] pdfReceipt)
    {
        LastError = null;
        var settings = configuration.GetSection("ReceiptEmail");
        var host = settings["SmtpHost"] ?? "smtp.gmail.com";
        var port = int.TryParse(settings["SmtpPort"], out var p) ? p : 587;
        var user = settings["SmtpUser"];
        var password = settings["SmtpPassword"];
        var fromAddress = settings["FromAddress"];
        if (string.IsNullOrWhiteSpace(fromAddress))
            fromAddress = user;

        if (string.IsNullOrWhiteSpace(user) || string.IsNullOrWhiteSpace(password) || string.IsNullOrWhiteSpace(fromAddress))
        {
            logger.LogWarning("Payment receipt email was not sent: ReceiptEmail:SmtpUser / SmtpPassword is not configured.");
            var found = string.Join(", ", settings.GetChildren().Select(c => c.Key));
            LastError = $"Missing: {(string.IsNullOrWhiteSpace(user) ? "SmtpUser " : "")}{(string.IsNullOrWhiteSpace(password) ? "SmtpPassword" : "")}. " +
                        $"ReceiptEmail keys the app can see: [{(found.Length == 0 ? "none" : found)}].";
            return false;
        }

        try
        {
            var receiptNo = payment.ReceiptNo ?? "receipt";

            using var message = new MailMessage
            {
                From = new MailAddress(fromAddress, settings["FromName"] ?? ClinicInfo.Name),
                Subject = $"Payment receipt {receiptNo}",
                IsBodyHtml = true,
                Body = ReceiptEmailTemplate.Build(patientName, payment, invoice)
            };
            message.To.Add(new MailAddress(recipient, patientName));
            message.Attachments.Add(new Attachment(new MemoryStream(pdfReceipt), $"{receiptNo}.pdf", "application/pdf"));

            using var client = new SmtpClient(host, port)
            {
                EnableSsl = true,
                Credentials = new NetworkCredential(user, password),
                Timeout = 20000
            };
            await client.SendMailAsync(message);
            return true;
        }
        catch (Exception exception)
        {
            var inner = exception.InnerException is null ? "" : " | " + exception.InnerException.Message;
            LastError = $"{exception.GetType().Name}: {exception.Message}{inner}";
            logger.LogWarning(exception, "Payment receipt email could not be sent.");
            return false;
        }
    }
}
