
using ClinicSystem.Data;
using ClinicSystem.Models.Entities;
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

    public PaymentController(
        ClinicDbContext db,
        CurrentUserService me)
    {
        _db = db;
        _me = me;
    }

    // =========================================================
    // PATIENT SECTION
    // =========================================================

    // 1. Patient views their invoices
    [Authorize(Roles = "Patient")]
    public async Task<IActionResult> MyInvoices()
    {
        var patientId = await _me.GetPatientIdAsync();

        if (patientId == null)
            return Forbid();

        var invoices = await _db.Invoices
            .Where(i => i.PatientId == patientId && !i.IsDeleted)
            .OrderByDescending(i => i.IssuedAt)
            .ToListAsync();

        return View(invoices);
    }

    // 2. Patient views payment page
    [Authorize(Roles = "Patient")]
    [HttpGet]
    public async Task<IActionResult> Checkout(string id)
    {
        var patientId = await _me.GetPatientIdAsync();

        if (patientId == null)
            return Forbid();

        var invoice = await _db.Invoices
            .FirstOrDefaultAsync(i =>
                i.InvoiceId == id &&
                i.PatientId == patientId &&
                !i.IsDeleted);

        if (invoice == null)
            return NotFound();

        if (invoice.Status == InvoiceStatus.Paid ||
            invoice.Status == InvoiceStatus.Cancelled)
        {
            TempData["Error"] = "This invoice cannot be paid.";
            return RedirectToAction(nameof(MyInvoices));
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
            return RedirectToAction(nameof(MyInvoices));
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

        if (!PaymentStatus.Methods.Contains(vm.PaymentMethod) ||
            vm.PaymentMethod == "Panel")
        {
            ModelState.AddModelError(
                nameof(vm.PaymentMethod),
                "Please select a valid payment method.");
        }

        var invoice = await _db.Invoices
            .FirstOrDefaultAsync(i =>
                i.InvoiceId == vm.InvoiceId &&
                i.PatientId == patientId &&
                !i.IsDeleted);

        if (invoice == null)
            return NotFound();

        if (invoice.Status == InvoiceStatus.Paid ||
            invoice.Status == InvoiceStatus.Cancelled)
        {
            TempData["Error"] = "This invoice cannot be paid.";
            return RedirectToAction(nameof(MyInvoices));
        }

        var paidAmount = await _db.Payments
            .Where(p => p.InvoiceId == invoice.InvoiceId &&
                        p.Status == PaymentStatus.Successful &&
                        !p.IsDeleted)
            .SumAsync(p => (decimal?)p.Amount) ?? 0;

        var remainingAmount = invoice.TotalAmount - paidAmount;

        if (remainingAmount <= 0)
            return RedirectToAction(nameof(MyInvoices));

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

        TempData["Success"] =
            "Payment successful! Your payment record has been saved.";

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

        var payments = await _db.Payments
            .Where(p => p.Invoice != null &&
                        p.Invoice.PatientId == patientId &&
                        !p.IsDeleted)
            .OrderByDescending(p => p.PaidAt)
            .Select(p => new PatientPaymentViewModel
            {
                PaymentId = p.PaymentId,
                InvoiceId = p.InvoiceId,
                InvoiceNo = p.Invoice!.InvoiceNo,
                Amount = p.Amount,
                PaymentMethod = p.PaymentMethod,
                Status = p.Status,
                ReceiptNo = p.ReceiptNo,
                PaidAt = p.PaidAt
            })
            .ToListAsync();

        return View(payments);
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
                PaidAt = p.PaidAt
            })
            .ToListAsync();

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
        if (!PaymentStatus.Methods.Contains(paymentMethod) ||
            amount <= 0)
        {
            TempData["Error"] = "Invalid payment information.";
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
    public async Task<IActionResult> UpdatePayment(
        string id,
        string paymentMethod,
        string status,
        string? transactionRef)
    {
        var payment = await _db.Payments
            .Include(p => p.Invoice)
            .FirstOrDefaultAsync(p =>
                p.PaymentId == id && !p.IsDeleted);

        if (payment == null)
            return NotFound();

        if (!PaymentStatus.Methods.Contains(paymentMethod) ||
            !PaymentStatus.All.Contains(status))
        {
            TempData["Error"] = "Invalid payment information.";
            return RedirectToAction(nameof(Index));
        }

        payment.PaymentMethod = paymentMethod;
        payment.Status = status;
        payment.TransactionRef = transactionRef;

        if (status == PaymentStatus.Successful)
            payment.PaidAt ??= DateTime.UtcNow;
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

        TempData["Success"] = "Payment updated successfully.";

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
            request.Status = LeaveStatus.Approved;

            request.Payment!.Status = PaymentStatus.Cancelled;
            request.Payment.PaidAt = null;

            var invoiceId = request.Payment.InvoiceId;

            var successfulTotal = await _db.Payments
                .Where(p =>
                    p.InvoiceId == invoiceId &&
                    p.PaymentId != request.PaymentId &&
                    p.Status == PaymentStatus.Successful &&
                    !p.IsDeleted)
                .SumAsync(p => (decimal?)p.Amount) ?? 0;

            var invoice = request.Payment.Invoice;

            if (invoice != null)
            {
                if (successfulTotal >= invoice.TotalAmount)
                {
                    invoice.Status = InvoiceStatus.Paid;
                }
                else if (successfulTotal > 0)
                {
                    invoice.Status = InvoiceStatus.PartiallyPaid;
                }
                else
                {
                    invoice.Status = InvoiceStatus.Unpaid;
                }
            }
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

        TempData["Success"] =
            "Cancellation request reviewed successfully.";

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
