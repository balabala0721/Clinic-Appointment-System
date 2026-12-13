using System.Data;

using ClinicSystem.Data;
using ClinicSystem.Models.Entities;
using ClinicSystem.Models.ViewModels;
using ClinicSystem.Models.ViewModels.PaymentVM;
using ClinicSystem.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicSystem.Controllers;

[Authorize]
public class PaymentController : Controller
{
    private readonly ClinicDbContext _db;
    private readonly CurrentUserService _me;
    private readonly IPaymentReceiptEmailSender _receiptEmailSender;
    private readonly PaymentReceiptPdfService _receiptPdfService;
    private readonly ILogger<PaymentController> _logger;
    private readonly IWebHostEnvironment _env;

    public PaymentController(
    ClinicDbContext db,
    CurrentUserService me,
    IPaymentReceiptEmailSender receiptEmailSender,
    PaymentReceiptPdfService receiptPdfService,
    ILogger<PaymentController> logger,
    IWebHostEnvironment env)
    {
        _db = db;
        _me = me;
        _receiptEmailSender = receiptEmailSender;
        _receiptPdfService = receiptPdfService;
        _logger = logger;
        _env = env;
    }

    // ---------------------------------------------------------
    // E-receipt helper: emails the PDF receipt to the patient's registered account email.
    // Never throws - a failed email must not undo a payment that is already saved.
    // ---------------------------------------------------------
    private sealed record ReceiptEmailResult(bool Sent, bool NoEmailOnFile, string? Email, string? Error = null);

    // In Development the warning also shows the technical reason, so a failed send is easy to diagnose.
    private string WithReason(string message, ReceiptEmailResult result) =>
        _env.IsDevelopment() && !string.IsNullOrWhiteSpace(result.Error)
            ? $"{message} [Dev reason: {result.Error}]"
            : message;

    private async Task<ReceiptEmailResult> TrySendReceiptEmailAsync(Payment payment, Invoice invoice, string patientId)
    {
        var contact = await _db.Patients
            .AsNoTracking()
            .Where(patient => patient.PatientId == patientId)
            .Select(patient => new { patient.User.FullName, patient.User.Email })
            .SingleOrDefaultAsync();

        if (contact == null || string.IsNullOrWhiteSpace(contact.Email))
            return new ReceiptEmailResult(false, true, null);

        try
        {
            var pdf = _receiptPdfService.Generate(payment, invoice, contact.FullName);
            var sent = await _receiptEmailSender.SendAsync(contact.Email, contact.FullName, payment, invoice, pdf);
            return new ReceiptEmailResult(sent, false, contact.Email, sent ? null : _receiptEmailSender.LastError);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Could not generate or send the e-receipt for payment {PaymentId}.", payment.PaymentId);
            return new ReceiptEmailResult(false, false, contact.Email, $"{ex.GetType().Name}: {ex.Message}");
        }
    }

    // =========================================================
    // PATIENT SECTION
    // =========================================================

    // Legacy route now redirects to the single patient bills and payment history page.
    [Authorize(Roles = "Patient")]
    public IActionResult MyInvoices() => RedirectToAction(nameof(MyPayments));

    // 2. Patient views payment page
    [Authorize(Roles = "Patient")]
    [HttpGet]
    public async Task<IActionResult> Checkout(string id)
    {
        var patientId = await _me.GetPatientIdAsync();

        if (patientId == null)
            return Forbid();

        var invoice = await _db.Invoices
            .Include(item => item.Items)
            .Include(item => item.Payments)
            .Include(item => item.Visit)
                .ThenInclude(visit => visit!.Prescriptions)
                    .ThenInclude(prescription => prescription.Drug)
            .FirstOrDefaultAsync(i =>
                i.InvoiceId == id &&
                i.PatientId == patientId &&
                !i.IsDeleted);

        if (invoice == null)
            return NotFound();

        if (RecalculateOpenInvoiceTotal(invoice))
            await _db.SaveChangesAsync();

        if (invoice.Status == InvoiceStatus.Paid ||
            invoice.Status == InvoiceStatus.Cancelled)
        {
            TempData["Error"] = "This invoice cannot be paid.";
            return RedirectToAction(nameof(MyPayments));
        }

        var paidAmount = await _db.Payments
            .Where(p => p.InvoiceId == id &&
                        p.Status == PaymentStatus.Successful &&
                        !p.IsDeleted)
            .SumAsync(p => (decimal?)p.Amount) ?? 0;

        var remainingAmount = invoice.TotalAmount - paidAmount;

        if (remainingAmount <= 0)
        {
            TempData["Error"] = "This invoice has already been paid.";
            return RedirectToAction(nameof(MyPayments));
        }

        var vm = new MakePaymentViewModel
        {
            InvoiceId = invoice.InvoiceId,
            InvoiceNo = invoice.InvoiceNo,
            TotalAmount = remainingAmount,
            SavedPaymentMethods = await GetSavedPaymentMethodsAsync(patientId)
        };

        return View(vm);
    }

    // 3. Patient makes a simulated payment
    [Authorize(Roles = "Patient")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Checkout(MakePaymentViewModel vm)
    {
        var patientId = await _me.GetPatientIdAsync();

        if (patientId == null)
            return Forbid();

        // Serialize checkout attempts for the same invoice so two simultaneous submissions
        // cannot both read the same outstanding balance and create duplicate payments.
        await using var transaction = await _db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        if (!PaymentStatus.Methods.Contains(vm.PaymentMethod) ||
            vm.PaymentMethod == "Panel")
        {
            ModelState.AddModelError(
                nameof(vm.PaymentMethod),
                "Please select a valid payment method.");
        }

        SavedPaymentMethod? selectedSavedMethod = null;
        if (!string.IsNullOrWhiteSpace(vm.SelectedSavedPaymentMethodId))
        {
            if (vm.PaymentMethod != "Card")
            {
                ModelState.AddModelError(nameof(vm.SelectedSavedPaymentMethodId), "Saved cards can only be used for card payments.");
            }
            else
            {
                selectedSavedMethod = await _db.SavedPaymentMethods.FirstOrDefaultAsync(method =>
                    method.SavedPaymentMethodId == vm.SelectedSavedPaymentMethodId &&
                    method.PatientId == patientId);
                if (selectedSavedMethod == null)
                    ModelState.AddModelError(nameof(vm.SelectedSavedPaymentMethodId), "That saved card is not available on your account.");
                else if (IsCardExpired(selectedSavedMethod.ExpiryMonth, selectedSavedMethod.ExpiryYear))
                    ModelState.AddModelError(nameof(vm.SelectedSavedPaymentMethodId), "That saved card has expired. Choose another card.");
            }
        }

        if (vm.SaveCardForFuturePayments)
        {
            if (vm.PaymentMethod != "Card" || selectedSavedMethod != null)
                ModelState.AddModelError(nameof(vm.SaveCardForFuturePayments), "Only a new card can be saved.");
            else
                ValidateNewCardMetadata(vm);
        }

        var invoice = await _db.Invoices
            .Include(item => item.Items)
            .Include(item => item.Payments)
            .Include(item => item.Visit)
                .ThenInclude(visit => visit!.Prescriptions)
                    .ThenInclude(prescription => prescription.Drug)
            .FirstOrDefaultAsync(i =>
                i.InvoiceId == vm.InvoiceId &&
                i.PatientId == patientId &&
                !i.IsDeleted);

        if (invoice == null)
            return NotFound();

        if (RecalculateOpenInvoiceTotal(invoice))
            await _db.SaveChangesAsync();

        if (invoice.Status == InvoiceStatus.Paid ||
            invoice.Status == InvoiceStatus.Cancelled)
        {
            TempData["Error"] = "This invoice cannot be paid.";
            return RedirectToAction(nameof(MyPayments));
        }

        var paidAmount = await _db.Payments
            .Where(p => p.InvoiceId == invoice.InvoiceId &&
                        p.Status == PaymentStatus.Successful &&
                        !p.IsDeleted)
            .SumAsync(p => (decimal?)p.Amount) ?? 0;

        var remainingAmount = invoice.TotalAmount - paidAmount;

        if (remainingAmount <= 0)
            return RedirectToAction(nameof(MyPayments));

        if (!ModelState.IsValid)
        {
            vm.InvoiceNo = invoice.InvoiceNo;
            vm.TotalAmount = remainingAmount;
            vm.SavedPaymentMethods = await GetSavedPaymentMethodsAsync(patientId);
            return View(vm);
        }

        // Simulated successful transaction
        var payment = new Payment
        {
            InvoiceId = invoice.InvoiceId,
            Amount = remainingAmount,
            PaymentMethod = vm.PaymentMethod,
            Status = PaymentStatus.Successful,
            TransactionRef = "TXN-" + Guid.NewGuid()
                .ToString("N")[..12].ToUpper(),
            ReceiptNo = "RCP-" + DateTime.UtcNow.ToString("yyyyMMddHHmmss")
                        + "-" + Guid.NewGuid().ToString("N")[..6].ToUpper(),
            PaidAt = DateTime.UtcNow,
            RecordedByUserId = null
        };

        _db.Payments.Add(payment);

        var savedCardWasAdded = false;
        var savedCardAlreadyExisted = false;
        if (vm.SaveCardForFuturePayments && selectedSavedMethod == null)
        {
            var duplicateCard = await _db.SavedPaymentMethods.AnyAsync(method =>
                method.PatientId == patientId &&
                method.CardBrand == vm.CardBrand &&
                method.LastFour == vm.CardLastFour &&
                method.ExpiryMonth == vm.CardExpiryMonth &&
                method.ExpiryYear == vm.CardExpiryYear);

            if (!duplicateCard)
            {
                _db.SavedPaymentMethods.Add(new SavedPaymentMethod
                {
                    PatientId = patientId,
                    PaymentMethodId = "demo_pm_" + Guid.NewGuid().ToString("N"),
                    CardBrand = vm.CardBrand!,
                    LastFour = vm.CardLastFour!,
                    ExpiryMonth = vm.CardExpiryMonth!.Value,
                    ExpiryYear = vm.CardExpiryYear!.Value,
                    CreatedAt = DateTime.UtcNow
                });
                savedCardWasAdded = true;
            }
            else
            {
                savedCardAlreadyExisted = true;
            }
        }

        invoice.Status = InvoiceStatus.Paid;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["Success"] = savedCardWasAdded
            ? "Demo payment successful. No real money was charged. Your payment record and receipt are ready; a demo card reference was saved."
            : savedCardAlreadyExisted
                ? "Demo payment successful. No real money was charged. The matching demo card was already saved, so no duplicate was added."
                : "Demo payment successful. No real money was charged. Your payment record and receipt are ready.";

        // Receipt goes out automatically once the payment is saved.
        var receipt = await TrySendReceiptEmailAsync(payment, invoice, patientId);
        if (receipt.Sent)
            TempData["Success"] = $"Demo payment successful. No real money was charged. E-receipt sent to {receipt.Email}. Check your inbox and spam folder.";
        else if (receipt.NoEmailOnFile)
            TempData["Warning"] = "Your payment was successful, but we could not send the e-receipt because no email address was found on your account. Update your profile and try again from payment details.";
        else
            TempData["Warning"] = WithReason("Payment successful, but the e-receipt could not be emailed right now. You can resend it from payment details.", receipt);

        return RedirectToAction(
            nameof(PaymentDetails),
            new { id = payment.PaymentId });
    }

    // 4. Patient views payment history
    [Authorize(Roles = "Patient")]
    public async Task<IActionResult> MyPayments()
    {
        var patientId = await _me.GetPatientIdAsync();
        if (patientId == null)
            return Forbid();

        var model = new PaymentHistoryViewModel
        {
            Invoices = await _db.Invoices
                .Include(invoice => invoice.Items)
                .Include(invoice => invoice.Payments)
                .Include(invoice => invoice.Visit)
                    .ThenInclude(visit => visit!.Prescriptions)
                        .ThenInclude(prescription => prescription.Drug)
                .Where(invoice => invoice.PatientId == patientId && !invoice.IsDeleted)
                .OrderByDescending(invoice => invoice.IssuedAt)
                .ToListAsync(),
            NewBillNotifications = await _db.Notifications
                .Where(notification => notification.UserId == _me.UserId &&
                                       notification.Type == "NewBill" &&
                                       !notification.IsRead)
                .OrderByDescending(notification => notification.CreatedAt)
                .ToListAsync()
        };

        var paymentIds = model.Invoices
            .SelectMany(invoice => invoice.Payments)
            .Select(payment => payment.PaymentId)
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (paymentIds.Count > 0)
        {
            model.PaymentsWithActiveCancellationRequests = (await _db.PaymentCancellationRequests
                .Where(request => paymentIds.Contains(request.PaymentId) &&
                                  (request.Status == LeaveStatus.Pending || request.Status == LeaveStatus.Approved))
                .Select(request => request.PaymentId)
                .ToListAsync())
                .ToHashSet(StringComparer.Ordinal);
        }

        var invoiceTotalsChanged = false;
        foreach (var invoice in model.Invoices)
            invoiceTotalsChanged |= RecalculateOpenInvoiceTotal(invoice);

        foreach (var notification in model.NewBillNotifications)
            notification.IsRead = true;
        if (invoiceTotalsChanged || model.NewBillNotifications.Count > 0)
            await _db.SaveChangesAsync();

        return View(model);
    }

    [Authorize(Roles = "Patient")]
    [HttpGet]
    public async Task<IActionResult> SavedPaymentMethods()
    {
        var patientId = await _me.GetPatientIdAsync();
        if (patientId == null)
            return Forbid();

        return View(await GetSavedPaymentMethodsAsync(patientId, includeExpired: true));
    }

    [Authorize(Roles = "Patient")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RemoveSavedPaymentMethod(string id)
    {
        var patientId = await _me.GetPatientIdAsync();
        if (patientId == null)
            return Forbid();

        var method = await _db.SavedPaymentMethods.FirstOrDefaultAsync(savedMethod =>
            savedMethod.SavedPaymentMethodId == id && savedMethod.PatientId == patientId);
        if (method == null)
            return NotFound();

        _db.SavedPaymentMethods.Remove(method);
        await _db.SaveChangesAsync();
        TempData["Success"] = "Saved payment method removed. Previous payment records and receipts were not changed.";

        return RedirectToAction(nameof(SavedPaymentMethods));
    }

    private async Task<List<SavedPaymentMethodViewModel>> GetSavedPaymentMethodsAsync(
        string patientId,
        bool includeExpired = false)
    {
        var now = DateTime.UtcNow;
        var query = _db.SavedPaymentMethods.Where(method => method.PatientId == patientId);
        if (!includeExpired)
        {
            query = query.Where(method => method.ExpiryYear > now.Year ||
                (method.ExpiryYear == now.Year && method.ExpiryMonth >= now.Month));
        }

        return await query
            .OrderByDescending(method => method.CreatedAt)
            .Select(method => new SavedPaymentMethodViewModel
            {
                SavedPaymentMethodId = method.SavedPaymentMethodId,
                CardBrand = method.CardBrand,
                LastFour = method.LastFour,
                ExpiryMonth = method.ExpiryMonth,
                ExpiryYear = method.ExpiryYear,
                IsExpired = method.ExpiryYear < now.Year ||
                    (method.ExpiryYear == now.Year && method.ExpiryMonth < now.Month)
            })
            .ToListAsync();
    }

    private static bool IsCardExpired(int expiryMonth, int expiryYear)
    {
        var now = DateTime.UtcNow;
        return expiryYear < now.Year || (expiryYear == now.Year && expiryMonth < now.Month);
    }

    private void ValidateNewCardMetadata(MakePaymentViewModel vm)
    {
        if (vm.CardBrand is not ("Visa" or "Mastercard"))
            ModelState.AddModelError(nameof(vm.CardBrand), "Only Visa and Mastercard can be saved in the demo.");

        if (vm.CardLastFour is not { Length: 4 } || !vm.CardLastFour.All(char.IsAsciiDigit))
            ModelState.AddModelError(nameof(vm.CardLastFour), "The card's last four digits are required.");

        if (!vm.CardExpiryMonth.HasValue || vm.CardExpiryMonth.Value is < 1 or > 12 ||
            !vm.CardExpiryYear.HasValue || IsCardExpired(vm.CardExpiryMonth.Value, vm.CardExpiryYear.Value))
        {
            ModelState.AddModelError(nameof(vm.CardExpiryMonth), "Enter a valid future expiry date.");
        }
    }

    private static bool RecalculateOpenInvoiceTotal(Invoice invoice)
    {
        if (invoice.Status == InvoiceStatus.Paid || invoice.Status == InvoiceStatus.Cancelled)
            return false;

        var changed = false;
        foreach (var prescription in invoice.Visit?.Prescriptions ?? [])
        {
            if (prescription.Drug == null)
                continue;

            var item = invoice.Items.FirstOrDefault(invoiceItem =>
                invoiceItem.PrescriptionId == prescription.PrescriptionId);
            if (item == null)
            {
                item = new InvoiceItem
                {
                    ItemType = InvoiceItemType.Drug,
                    PrescriptionId = prescription.PrescriptionId,
                    Description = prescription.Drug.DrugName,
                    Quantity = prescription.Quantity,
                    UnitPrice = prescription.Drug.UnitPrice
                };
                invoice.Items.Add(item);
                changed = true;
                continue;
            }

            if (item.ItemType != InvoiceItemType.Drug ||
                item.Description != prescription.Drug.DrugName ||
                item.Quantity != prescription.Quantity)
            {
                item.ItemType = InvoiceItemType.Drug;
                item.Description = prescription.Drug.DrugName;
                item.Quantity = prescription.Quantity;
                changed = true;
            }
        }

        var chargeItems = invoice.Items
            .Where(item => item.ItemType == InvoiceItemType.Consultation || item.ItemType == InvoiceItemType.Drug)
            .ToList();
        if (chargeItems.Count == 0)
            return changed;

        var total = chargeItems.Sum(item => item.Quantity * item.UnitPrice);
        var paidAmount = invoice.Payments
            .Where(payment => payment.Status == PaymentStatus.Successful && !payment.IsDeleted)
            .Sum(payment => payment.Amount);
        var status = paidAmount >= total
            ? InvoiceStatus.Paid
            : paidAmount > 0
                ? InvoiceStatus.PartiallyPaid
                : InvoiceStatus.Unpaid;
        changed |= invoice.Subtotal != total || invoice.TotalAmount != total || invoice.Status != status;

        invoice.Subtotal = total;
        invoice.TotalAmount = total;
        invoice.Status = status;
        return changed;
    }

    // 5. Patient views transaction details
    [Authorize(Roles = "Patient")]
    public async Task<IActionResult> PaymentDetails(string id)
    {
        var patientId = await _me.GetPatientIdAsync();

        if (patientId == null)
            return Forbid();

        var payment = await _db.Payments
            .Where(p => p.PaymentId == id &&
                        p.Invoice != null &&
                        p.Invoice.PatientId == patientId &&
                        !p.IsDeleted)
            .Select(p => new PaymentDetailsViewModel
            {
                PaymentId = p.PaymentId,
                InvoiceId = p.InvoiceId,
                InvoiceNo = p.Invoice!.InvoiceNo,
                PatientName = p.Invoice.Patient!.User.FullName,
                VisitId = p.Invoice.VisitId,
                Amount = p.Amount,
                PaymentMethod = p.PaymentMethod,
                Status = p.Status,
                TransactionRef = p.TransactionRef,
                ReceiptNo = p.ReceiptNo,
                PaidAt = p.PaidAt
            })
            .FirstOrDefaultAsync();

        if (payment == null)
            return NotFound();

        var latestRequest = await _db.PaymentCancellationRequests
            .AsNoTracking()
            .Where(r => r.PaymentId == id)
            .OrderByDescending(r => r.CreatedAt)
            .FirstOrDefaultAsync();
        if (latestRequest != null)
        {
            payment.CancellationStatus = latestRequest.Status;
            payment.CancellationReason = latestRequest.Reason;
            payment.CancellationRejectionReason = latestRequest.RejectionReason;
            payment.CancellationRequestedAt = latestRequest.CreatedAt;
        }

        return View(payment);
    }

    [Authorize(Roles = "Patient")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> EmailReceipt(string id)
    {
        var patientId = await _me.GetPatientIdAsync();
        if (patientId == null)
            return Forbid();

        var payment = await _db.Payments
            .Include(item => item.Invoice)
            .FirstOrDefaultAsync(item => item.PaymentId == id &&
                                         item.Invoice != null &&
                                         item.Invoice.PatientId == patientId &&
                                         !item.IsDeleted);
        if (payment == null)
            return NotFound();

        if (payment.Status != PaymentStatus.Successful || payment.Invoice == null || string.IsNullOrWhiteSpace(payment.ReceiptNo) || payment.PaidAt == null)
        {
            TempData["Error"] = "Only successful payments have a receipt to email.";
            return RedirectToAction(nameof(PaymentDetails), new { id });
        }

        var receipt = await TrySendReceiptEmailAsync(payment, payment.Invoice, patientId);
        if (receipt.Sent)
            TempData["Success"] = $"Receipt sent to {receipt.Email}. Check your inbox and spam folder.";
        else if (receipt.NoEmailOnFile)
            TempData["Warning"] = "We could not find an email address on your patient account. Please update your profile or contact the clinic.";
        else
            TempData["Warning"] = WithReason("Receipt email was not sent. Please try again later or contact the clinic.", receipt);

        return RedirectToAction(nameof(PaymentDetails), new { id });
    }

    // Patient downloads a PDF receipt. Ownership is checked against the signed-in patient.
    [Authorize(Roles = "Patient")]
    [HttpGet]
    public async Task<IActionResult> DownloadReceipt(string id)
    {
        var patientId = await _me.GetPatientIdAsync();
        if (patientId == null) return Forbid();

        var payment = await _db.Payments
            .Include(p => p.Invoice)
                .ThenInclude(i => i!.Patient)
                    .ThenInclude(patient => patient!.User)
            .FirstOrDefaultAsync(p => p.PaymentId == id &&
                                      p.Invoice != null &&
                                      p.Invoice.PatientId == patientId &&
                                      !p.IsDeleted);

        if (payment?.Invoice?.Patient?.User == null) return NotFound();
        if (payment.Status != PaymentStatus.Successful || payment.PaidAt == null ||
            string.IsNullOrWhiteSpace(payment.ReceiptNo))
        {
            TempData["Error"] = "A receipt is available only for a successful payment.";
            return RedirectToAction(nameof(PaymentDetails), new { id });
        }

        var pdf = _receiptPdfService.Generate(payment, payment.Invoice, payment.Invoice.Patient.User.FullName);
        return File(pdf, "application/pdf", $"{payment.ReceiptNo}.pdf");
    }

    // Patient views their own previous cancellation requests and the clinic's decisions
    [Authorize(Roles = "Patient")]
    [HttpGet]
    public async Task<IActionResult> MyCancellationRequests()
    {
        var patientId = await _me.GetPatientIdAsync();
        if (patientId == null)
            return Forbid();

        var requests = await _db.PaymentCancellationRequests
            .AsNoTracking()
            .Where(r => r.Payment != null &&
                        r.Payment.Invoice != null &&
                        r.Payment.Invoice.PatientId == patientId)
            .OrderByDescending(r => r.CreatedAt)
            .Select(r => new PatientCancellationRequestViewModel
            {
                RequestId = r.RequestId,
                PaymentId = r.PaymentId,
                InvoiceNo = r.Payment!.Invoice!.InvoiceNo,
                ReceiptNo = r.Payment.ReceiptNo,
                Amount = r.Payment.Amount,
                PaymentMethod = r.Payment.PaymentMethod,
                Reason = r.Reason,
                Status = r.Status,
                RejectionReason = r.RejectionReason,
                CreatedAt = r.CreatedAt,
                ReviewedAt = r.ReviewedAt
            })
            .ToListAsync();

        return View("CancellationRequests", requests);
    }

    // 6. Patient submits cancellation request
    [Authorize(Roles = "Patient")]
    [HttpGet]
    public async Task<IActionResult> RequestCancellation(string id)
    {
        var patientId = await _me.GetPatientIdAsync();

        if (patientId == null)
            return Forbid();

        var payment = await _db.Payments
            .Include(p => p.Invoice)
            .FirstOrDefaultAsync(p =>
                p.PaymentId == id &&
                p.Invoice!.PatientId == patientId &&
                !p.IsDeleted);

        if (payment == null)
            return NotFound();

        if (payment.Status != PaymentStatus.Successful)
        {
            TempData["Error"] =
                "Only successful payments can be submitted for cancellation.";
            return RedirectToAction(nameof(MyPayments));
        }

        var existingRequest = await _db.PaymentCancellationRequests
            .AnyAsync(r => r.PaymentId == id &&
                           (r.Status == LeaveStatus.Pending ||
                            r.Status == LeaveStatus.Approved));

        if (existingRequest)
        {
            TempData["Error"] =
                "This payment already has a pending or approved cancellation request.";
            return RedirectToAction(nameof(MyCancellationRequests));
        }

        return View(new CancellationRequestViewModel
        {
            PaymentId = id
        });
    }

    [Authorize(Roles = "Patient")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RequestCancellation(
        CancellationRequestViewModel vm)
    {
        var patientId = await _me.GetPatientIdAsync();

        if (patientId == null)
            return Forbid();

        var payment = await _db.Payments
            .Include(p => p.Invoice)
            .FirstOrDefaultAsync(p =>
                p.PaymentId == vm.PaymentId &&
                p.Invoice!.PatientId == patientId &&
                !p.IsDeleted);

        if (payment == null)
            return NotFound();

        if (payment.Status != PaymentStatus.Successful)
        {
            TempData["Error"] = "Only successful payments can be submitted for cancellation.";
            return RedirectToAction(nameof(MyPayments));
        }

        var existingRequest = await _db.PaymentCancellationRequests
            .AnyAsync(r => r.PaymentId == vm.PaymentId &&
                           (r.Status == LeaveStatus.Pending ||
                            r.Status == LeaveStatus.Approved));

        if (existingRequest)
        {
            TempData["Error"] = "This payment already has a pending or approved cancellation request.";
            return RedirectToAction(nameof(MyCancellationRequests));
        }

        vm.Reason = (vm.Reason ?? "").Trim();
        if (string.IsNullOrWhiteSpace(vm.Reason))
            ModelState.AddModelError(nameof(vm.Reason), "Please provide a reason.");

        if (!ModelState.IsValid)
            return View(vm);

        var request = new PaymentCancellationRequest
        {
            PaymentId = payment.PaymentId,
            RequestedBy = _me.UserId,
            Reason = vm.Reason,
            Status = LeaveStatus.Pending,
            CreatedAt = DateTime.UtcNow
        };

        _db.PaymentCancellationRequests.Add(request);

        await _db.SaveChangesAsync();

        TempData["Success"] =
            "Your cancellation request has been submitted. The clinic will review it and the result will show on this page.";

        return RedirectToAction(nameof(MyCancellationRequests));
    }

    // =========================================================
    // ADMIN SECTION
    // =========================================================

    // 7. Admin views and searches all payment records
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Index(
        string? search,
        DateTime? paymentDate,
        string? status)
    {
        var query = _db.Payments
            .Where(p => !p.IsDeleted)
            .Include(p => p.Invoice!)
                .ThenInclude(i => i.Patient!)
                    .ThenInclude(p => p.User)
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(search))
        {
            query = query.Where(p =>
                p.PaymentId.Contains(search) ||
                p.Invoice!.Patient!.User.FullName.Contains(search));
        }

        if (paymentDate.HasValue)
        {
            var date = paymentDate.Value.Date;

            query = query.Where(p =>
                p.PaidAt.HasValue &&
                p.PaidAt.Value.Date == date);
        }

        if (!string.IsNullOrWhiteSpace(status))
        {
            query = query.Where(p => p.Status == status);
        }

        var records = await query
            .OrderByDescending(p => p.PaidAt)
            .Select(p => new AdminPaymentViewModel
            {
                PaymentId = p.PaymentId,
                InvoiceNo = p.Invoice!.InvoiceNo,
                PatientName = p.Invoice.Patient!.User.FullName,
                Amount = p.Amount,
                PaymentMethod = p.PaymentMethod,
                Status = p.Status,
                TransactionRef = p.TransactionRef,
                PaidAt = p.PaidAt
            })
            .ToListAsync();

        var invoiceOptions = await _db.Invoices
            .Where(invoice => !invoice.IsDeleted &&
                              invoice.Status != InvoiceStatus.Paid &&
                              invoice.Status != InvoiceStatus.Cancelled)
            .Include(invoice => invoice.Patient!)
                .ThenInclude(patient => patient.User)
            .Include(invoice => invoice.Payments)
            .OrderBy(invoice => invoice.IssuedAt)
            .ToListAsync();

        ViewBag.InvoiceOptions = invoiceOptions
            .Select(invoice => new PaymentInvoiceOptionViewModel
            {
                InvoiceId = invoice.InvoiceId,
                InvoiceNo = invoice.InvoiceNo,
                PatientName = invoice.Patient?.User?.FullName ?? "Unknown patient",
                TotalAmount = invoice.TotalAmount,
                PaidAmount = invoice.Payments
                    .Where(payment => payment.Status == PaymentStatus.Successful && !payment.IsDeleted)
                    .Sum(payment => payment.Amount)
            })
            .Where(invoice => invoice.TotalAmount > invoice.PaidAmount)
            .ToList();

        ViewBag.Search = search;
        ViewBag.PaymentDate = paymentDate?.ToString("yyyy-MM-dd");
        ViewBag.Status = status;

        return View(records);
    }

    // 8. Admin manually records a payment received by clinic
    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RecordPayment(
        string invoiceId,
        string paymentMethod,
        decimal amount)
    {
        if (string.IsNullOrWhiteSpace(invoiceId) ||
            string.IsNullOrWhiteSpace(paymentMethod) ||
            !PaymentStatus.Methods.Contains(paymentMethod) ||
            amount <= 0)
        {
            TempData["Error"] = "Select an invoice and payment method, and enter an amount greater than zero.";
            return RedirectToAction(nameof(Index));
        }

        var invoice = await _db.Invoices
            .FirstOrDefaultAsync(i =>
                i.InvoiceId == invoiceId &&
                !i.IsDeleted);

        if (invoice == null)
            return NotFound();

        if (invoice.Status == InvoiceStatus.Paid ||
            invoice.Status == InvoiceStatus.Cancelled)
        {
            TempData["Error"] = "This invoice cannot receive payment.";
            return RedirectToAction(nameof(Index));
        }

        var paidAmount = await _db.Payments
            .Where(p => p.InvoiceId == invoiceId &&
                        p.Status == PaymentStatus.Successful &&
                        !p.IsDeleted)
            .SumAsync(p => (decimal?)p.Amount) ?? 0;

        var remainingAmount = invoice.TotalAmount - paidAmount;

        if (amount > remainingAmount)
        {
            TempData["Error"] =
                $"Amount exceeds the outstanding balance of RM {remainingAmount:N2}.";
            return RedirectToAction(nameof(Index));
        }

        var payment = new Payment
        {
            InvoiceId = invoiceId,
            Amount = amount,
            PaymentMethod = paymentMethod,
            Status = PaymentStatus.Successful,
            TransactionRef = "COUNTER-" + Guid.NewGuid()
                .ToString("N")[..10].ToUpper(),
            ReceiptNo = "RCP-" + Guid.NewGuid()
                .ToString("N")[..12].ToUpper(),
            PaidAt = DateTime.UtcNow,
            RecordedByUserId = _me.UserId
        };

        _db.Payments.Add(payment);

        invoice.Status =
            paidAmount + amount >= invoice.TotalAmount
                ? InvoiceStatus.Paid
                : InvoiceStatus.PartiallyPaid;

        await _db.SaveChangesAsync();

        var counterReceipt = await TrySendReceiptEmailAsync(payment, invoice, invoice.PatientId);
        TempData["Success"] = counterReceipt.Sent
            ? $"Payment record added. E-receipt emailed to {counterReceipt.Email}."
            : "Payment record added successfully.";
        if (!counterReceipt.Sent)
            TempData["Warning"] = counterReceipt.NoEmailOnFile
                ? "The patient has no email on file, so no e-receipt was sent."
                : WithReason("The e-receipt could not be emailed. The patient can resend it from payment details.", counterReceipt);

        return RedirectToAction(nameof(Index));
    }

    // 9. Admin updates payment information
    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdatePayment(string id, string? status)
    {
        var payment = await _db.Payments
            .Include(p => p.Invoice)
            .FirstOrDefaultAsync(p =>
                p.PaymentId == id && !p.IsDeleted);

        if (payment == null)
            return NotFound();

        if (string.IsNullOrWhiteSpace(status) ||
            !PaymentStatus.All.Contains(status, StringComparer.Ordinal))
        {
            TempData["Error"] = "Select a valid payment status before saving.";
            return RedirectToAction(nameof(Index));
        }

        var becameSuccessful = status == PaymentStatus.Successful && payment.Status != PaymentStatus.Successful;
        payment.Status = status;

        if (status == PaymentStatus.Successful)
        {
            payment.PaidAt ??= DateTime.UtcNow;
            payment.ReceiptNo ??= "RCP-" + DateTime.UtcNow.ToString("yyyyMMdd") + "-" + Guid.NewGuid().ToString("N")[..8].ToUpperInvariant();
        }
        else
            payment.PaidAt = null;

        if (payment.Invoice != null)
        {
            var successfulTotal = await _db.Payments
                .Where(p =>
                    p.InvoiceId == payment.InvoiceId &&
                    p.PaymentId != payment.PaymentId &&
                    p.Status == PaymentStatus.Successful &&
                    !p.IsDeleted)
                .SumAsync(p => (decimal?)p.Amount) ?? 0;

            if (status == PaymentStatus.Successful)
                successfulTotal += payment.Amount;

            if (successfulTotal >= payment.Invoice.TotalAmount)
                payment.Invoice.Status = InvoiceStatus.Paid;
            else if (successfulTotal > 0)
                payment.Invoice.Status = InvoiceStatus.PartiallyPaid;
            else
                payment.Invoice.Status = InvoiceStatus.Unpaid;
        }

        await _db.SaveChangesAsync();

        TempData["Success"] = $"Payment status updated to {status}.";

        // Only email when a payment newly turns Successful, so re-saving never spams the patient.
        if (becameSuccessful && payment.Invoice != null)
        {
            var receipt = await TrySendReceiptEmailAsync(payment, payment.Invoice, payment.Invoice.PatientId);
            if (receipt.Sent)
                TempData["Success"] = $"Payment status updated to {status}. E-receipt emailed to {receipt.Email}.";
            else
                TempData["Warning"] = receipt.NoEmailOnFile
                    ? "Status updated, but the patient has no email on file, so no e-receipt was sent."
                    : WithReason("Status updated, but the e-receipt could not be emailed. The patient can resend it from payment details.", receipt);
        }

        return RedirectToAction(nameof(Index));
    }

    // 10. Admin views cancellation requests
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> CancellationRequests()
    {
        var requests = await _db.PaymentCancellationRequests
            .Include(r => r.Payment!)
                .ThenInclude(p => p.Invoice!)
                    .ThenInclude(i => i.Patient!)
                        .ThenInclude(p => p.User)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return View("AdminCancellationRequests", requests);
    }

    // 11. Admin approves or rejects cancellation
    [Authorize(Roles = "Admin")]
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> ReviewCancellation(
        string id,
        string decision,
        string? rejectionReason)
    {
        var request = await _db.PaymentCancellationRequests
            .Include(r => r.Payment!)
                .ThenInclude(p => p.Invoice)
            .FirstOrDefaultAsync(r => r.RequestId == id);

        if (request == null)
            return NotFound();

        if (request.Status != LeaveStatus.Pending)
        {
            TempData["Error"] =
                "This cancellation request has already been reviewed.";
            return RedirectToAction(nameof(CancellationRequests));
        }

        if (decision == "Approved")
        {
            // Approval records the clinic's decision only. It does not prove that a refund
            // has been paid, so preserve the original successful payment and receipt.
            request.Status = LeaveStatus.Approved;
        }
        else if (decision == "Rejected")
        {
            if (string.IsNullOrWhiteSpace(rejectionReason))
            {
                TempData["Error"] =
                    "A rejection reason is required.";
                return RedirectToAction(nameof(CancellationRequests));
            }

            request.Status = LeaveStatus.Rejected;
            request.RejectionReason = rejectionReason.Trim();
        }
        else
        {
            return BadRequest("Invalid decision.");
        }

        request.ReviewedByUserId = _me.UserId;
        request.ReviewedAt = DateTime.UtcNow;

        await _db.SaveChangesAsync();

        TempData["Success"] = decision == "Approved"
            ? "Cancellation request approved. The payment remains recorded as successful until a refund is actually processed."
            : "Cancellation request rejected.";

        return RedirectToAction(nameof(CancellationRequests));
    }

    // 12. Admin payment summary
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Summary()
    {
        var payments = _db.Payments.Where(p => !p.IsDeleted);

        var vm = new PaymentSummaryViewModel
        {
            TotalPaymentsReceived = await payments
                .Where(p => p.Status == PaymentStatus.Successful)
                .SumAsync(p => (decimal?)p.Amount) ?? 0,

            SuccessfulPayments = await payments
                .CountAsync(p => p.Status == PaymentStatus.Successful),

            PendingPayments = await payments
                .CountAsync(p => p.Status == PaymentStatus.Pending),

            FailedPayments = await payments
                .CountAsync(p => p.Status == PaymentStatus.Failed),

            TotalRecords = await payments.CountAsync()
        };

        return View(vm);
    }
}
