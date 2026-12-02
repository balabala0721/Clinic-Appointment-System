
using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models.ViewModels.PaymentVM;

// Patient payment history
public class PatientPaymentViewModel
{
    public string PaymentId { get; set; } = "";
    public string InvoiceId { get; set; } = "";
    public string InvoiceNo { get; set; } = "";
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "";
    public string Status { get; set; } = "";
    public string? ReceiptNo { get; set; }
    public DateTime? PaidAt { get; set; }
}

// Payment transaction details
public class PaymentDetailsViewModel
{
    public string PaymentId { get; set; } = "";
    public string InvoiceId { get; set; } = "";
    public string InvoiceNo { get; set; } = "";
    public string VisitId { get; set; } = "";
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "";
    public string Status { get; set; } = "";
    public string? TransactionRef { get; set; }
    public string? ReceiptNo { get; set; }
    public DateTime? PaidAt { get; set; }
}

// Patient checkout
public class MakePaymentViewModel
{
    public string InvoiceId { get; set; } = "";

    public string InvoiceNo { get; set; } = "";

    public decimal TotalAmount { get; set; }

    [Required]
    public string PaymentMethod { get; set; } = "FPX";

    public List<string> AvailableMethods { get; set; } =
        new() { "Cash", "Card", "FPX", "EWallet" };
}

// Cancellation request
public class CancellationRequestViewModel
{
    public string PaymentId { get; set; } = "";

    [Required(ErrorMessage = "Please provide a reason.")]
    [StringLength(500)]
    public string Reason { get; set; } = "";
}

// Administrator payment list
public class AdminPaymentViewModel
{
    public string PaymentId { get; set; } = "";
    public string InvoiceNo { get; set; } = "";
    public string PatientName { get; set; } = "";
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "";
    public string Status { get; set; } = "";
    public DateTime? PaidAt { get; set; }
}

// Administrator payment summary
public class PaymentSummaryViewModel
{
    public decimal TotalPaymentsReceived { get; set; }
    public int SuccessfulPayments { get; set; }
    public int PendingPayments { get; set; }
    public int FailedPayments { get; set; }
    public int TotalRecords { get; set; }
}
