using System.Net;
using ClinicSystem.Config;
using ClinicSystem.Models.Entities;

namespace ClinicSystem.Services;

/// <summary>HTML body for the payment receipt email (table layout + inline styles so it renders in Gmail/Outlook).</summary>
public static class ReceiptEmailTemplate
{
    public static string Build(string patientName, Payment payment, Invoice invoice)
    {
        static string E(string? value) => WebUtility.HtmlEncode(value ?? "-");

        var receiptNo = payment.ReceiptNo ?? "-";
        var paidAt = payment.PaidAt is { } utc
            ? ClinicClock.FromUtc(utc).ToString("dd MMM yyyy, hh:mm tt")
            : "-";
        var method = payment.PaymentMethod switch
        {
            "FPX" => "Online Banking (FPX)",
            "EWallet" => "E-Wallet",
            var other => other
        };

        static string Row(string label, string value, bool last = false) =>
            $"""
            <tr>
              <td style="padding:12px 0;{(last ? "" : "border-bottom:1px solid #eef1f3;")}color:#56636f;font-size:14px">{label}</td>
              <td align="right" style="padding:12px 0;{(last ? "" : "border-bottom:1px solid #eef1f3;")}color:#1d2733;font-size:14px;font-weight:700">{value}</td>
            </tr>
            """;

        return $"""
            <!DOCTYPE html>
            <html>
            <body style="margin:0;padding:0;background:#f5f7f8;font-family:Segoe UI,Arial,sans-serif;color:#1d2733">
              <table role="presentation" width="100%" cellpadding="0" cellspacing="0" style="background:#f5f7f8;padding:28px 12px">
                <tr><td align="center">
                  <table role="presentation" width="560" cellpadding="0" cellspacing="0" style="max-width:560px;width:100%;background:#ffffff;border-radius:16px;overflow:hidden;box-shadow:0 6px 24px rgba(15,118,110,.12)">
                    <tr>
                      <td style="background:#0f766e;padding:26px 30px;color:#ffffff">
                        <div style="font-size:20px;font-weight:700">{E(ClinicInfo.Name)}</div>
                        <div style="font-size:12px;opacity:.85;margin-top:4px">{E(ClinicInfo.Address)}</div>
                      </td>
                    </tr>
                    <tr>
                      <td align="center" style="padding:30px 30px 8px">
                        <div style="display:inline-block;width:56px;height:56px;line-height:56px;border-radius:50%;background:#15803d;color:#ffffff;font-size:30px;font-weight:700">&#10003;</div>
                        <div style="font-size:22px;font-weight:800;margin-top:14px">Payment successful</div>
                        <div style="color:#56636f;font-size:14px;margin-top:6px">Dear {E(patientName)}, thank you. We have received your payment.</div>
                      </td>
                    </tr>
                    <tr>
                      <td align="center" style="padding:12px 30px 8px">
                        <div style="background:#e3f2f0;border-radius:14px;padding:18px 10px">
                          <div style="font-size:11px;letter-spacing:.1em;text-transform:uppercase;color:#56636f;font-weight:700">Amount paid</div>
                          <div style="font-size:34px;font-weight:800;color:#0f766e;margin-top:4px">RM {payment.Amount:N2}</div>
                          <div style="font-size:13px;color:#0b5d56;margin-top:6px;font-weight:600">Receipt {E(receiptNo)}</div>
                        </div>
                      </td>
                    </tr>
                    <tr>
                      <td style="padding:10px 30px 6px">
                        <table role="presentation" width="100%" cellpadding="0" cellspacing="0">
                          {Row("Invoice", E(invoice.InvoiceNo))}
                          {Row("Payment date", E(paidAt))}
                          {Row("Payment method", E(method))}
                          {Row("Transaction reference", E(payment.TransactionRef), last: true)}
                        </table>
                      </td>
                    </tr>
                    <tr>
                      <td style="padding:14px 30px 26px;color:#56636f;font-size:13px;line-height:1.5">
                        Your PDF receipt is attached. You can also view or print it any time from <strong>My Payment History</strong>.
                      </td>
                    </tr>
                    <tr>
                      <td align="center" style="background:#f8fafb;border-top:1px solid #eef1f3;padding:18px 30px;color:#6b7783;font-size:12px;line-height:1.6">
                        {E(ClinicInfo.Name)} &middot; {E(ClinicInfo.Phone)} &middot; {E(ClinicInfo.Email)}<br />
                        This is an automated message. Please do not reply.
                      </td>
                    </tr>
                  </table>
                </td></tr>
              </table>
            </body>
            </html>
            """;
    }
}
