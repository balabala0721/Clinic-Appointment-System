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

    public PaymentController(
    ClinicDbContext db,
    CurrentUserService me,
    IPaymentReceiptEmailSender receiptEmailSender,
    PaymentReceiptPdfService receiptPdfService)
    {
        _db = db;
        _me = me;
        _receiptEmailSender = receiptEmailSender;
        _receiptPdfService = receiptPdfService;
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
            TotalAmount = remainingAmount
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
            vm.TotalAmount = remainingAmount;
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

        invoice.Status = InvoiceStatus.Paid;

        await _db.SaveChangesAsync();
        await transaction.CommitAsync();

        TempData["Success"] = "Demo payment successful. No real money was charged. Your payment record and receipt are ready.";

        if (vm.SendEReceipt)
        {
            var patientContact = await _db.Patients
                .Where(patient => patient.PatientId == patientId)
                .Select(patient => new { patient.User.FullName, patient.User.Email })
                .SingleOrDefaultAsync();

            if (patientContact == null || string.IsNullOrWhiteSpace(patientContact.Email))
            {
                TempData["Warning"] = "Your payment was successful, but we could not send the e-receipt because no email address was found on your account. Update your profile and try again from payment details.";
            }
            else
            {
                var pdfReceipt = _receiptPdfService.Generate(payment, invoice, patientContact.FullName);
                if (await _receiptEmailSender.SendAsync(patientContact.Email, patientContact.FullName, payment, invoice, pdfReceipt))
                    TempData["Success"] = $"Payment successful. E-receipt sent to {patientContact.Email}. Check your inbox and spam folder.";
                else
                    TempData["Warning"] = "Payment successful, but the e-receipt was not sent. Check the Brevo API key and verified sender address in the app's ReceiptEmail settings, then try again from payment details.";
            }
        }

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

        var invoiceTotalsChanged = false;
        foreach (var invoice in model.Invoices)
            invoiceTotalsChanged |= RecalculateOpenInvoiceTotal(invoice);

        foreach (var notification in model.NewBillNotifications)
            notification.IsRead = true;
        if (invoiceTotalsChanged || model.NewBillNotifications.Count > 0)
            await _db.SaveChangesAsync();

        return View(model);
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

        var patientContact = await _db.Patients
            .Where(patient => patient.PatientId == patientId)
            .Select(patient => new { patient.User.FullName, patient.User.Email })
            .SingleOrDefaultAsync();
        if (patientContact == null || string.IsNullOrWhiteSpace(patientContact.Email))
        {
            TempData["Warning"] = "We could not find an email address on your patient account. Please update your profile or contact the clinic.";
            return RedirectToAction(nameof(PaymentDetails), new { id });
        }

        var pdfReceipt = _receiptPdfService.Generate(payment, payment.Invoice, patientContact.FullName);

        if (await _receiptEmailSender.SendAsync(patientContact.Email, patientContact.FullName, payment, payment.Invoice, pdfReceipt))
            TempData["Success"] = $"Receipt sent to {patientContact.Email}. Check your inbox and spam folder.";
        else
            TempData["Warning"] = "Receipt email was not sent. Check the Brevo API key and verified sender address in the app's ReceiptEmail settings, then try again.";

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
                           r.Status == LeaveStatus.Pending);

        if (existingRequest)
        {
            TempData["Error"] =
                "You already have a pending cancellation request.";
            return RedirectToAction(nameof(MyPayments));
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
            return BadRequest("This payment cannot be cancelled.");

        var existingRequest = await _db.PaymentCancellationRequests
            .AnyAsync(r => r.PaymentId == vm.PaymentId &&
                           r.Status == LeaveStatus.Pending);

        if (existingRequest)
            return BadRequest("A pending request already exists.");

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
            "Your cancellation request has been submitted.";

        return RedirectToAction(nameof(MyPayments));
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

        TempData["Success"] = "Payment record added successfully.";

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

        return View(requests);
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
