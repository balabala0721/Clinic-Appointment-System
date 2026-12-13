using ClinicSystem.Models.Entities;
using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models.ViewModels.PaymentVM;

public class MakePaymentViewModel
{
    public string InvoiceId { get; set; } = "";
    public string InvoiceNo { get; set; } = "";

    [Display(Name = "Amount")]
    [DataType(DataType.Currency)]
    public decimal TotalAmount { get; set; }

    [Required(ErrorMessage = "Please select a payment method.")]
    [Display(Name = "Payment Method")]
    public string PaymentMethod { get; set; } = "";

    [Display(Name = "Email an e-receipt to my account email")]
    public bool SendEReceipt { get; set; }
}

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

public class PaymentDetailsViewModel
{
    public string PaymentId { get; set; } = "";
    public string InvoiceId { get; set; } = "";
    public string InvoiceNo { get; set; } = "";
    public string PatientName { get; set; } = "";
    public string VisitId { get; set; } = "";
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "";
    public string Status { get; set; } = "";
    public string? TransactionRef { get; set; }
    public string? ReceiptNo { get; set; }
    public DateTime? PaidAt { get; set; }
}

public class CancellationRequestViewModel
{
    public string PaymentId { get; set; } = "";

    [Required(ErrorMessage = "Please provide a reason.")]
    [StringLength(500)]
    [Display(Name = "Cancellation Reason")]
    public string Reason { get; set; } = "";
}

public class AdminPaymentViewModel
{
    public string PaymentId { get; set; } = "";
    public string InvoiceNo { get; set; } = "";
    public string PatientName { get; set; } = "";
    public decimal Amount { get; set; }
    public string PaymentMethod { get; set; } = "";
    public string Status { get; set; } = "";
    public string? TransactionRef { get; set; }
    public DateTime? PaidAt { get; set; }
}

public class PaymentSummaryViewModel
{
    public decimal TotalPaymentsReceived { get; set; }
    public int SuccessfulPayments { get; set; }
    public int PendingPayments { get; set; }
    public int FailedPayments { get; set; }
    public int TotalRecords { get; set; }
}

public class PaymentInvoiceOptionViewModel
{
    public string InvoiceId { get; set; } = "";
    public string InvoiceNo { get; set; } = "";
    public string PatientName { get; set; } = "";
    public decimal TotalAmount { get; set; }
    public decimal PaidAmount { get; set; }
}
