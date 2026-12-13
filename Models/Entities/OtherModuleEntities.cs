using ClinicSystem.Models.Entities;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using ClinicSystem.Models.Account;

namespace ClinicSystem.Models.Entities;

// Tables owned by teammates' modules. They're defined here so ONE migration builds the
// whole database. Teammates: add properties to these classes rather than creating new ones,
// then run Add-Migration.

// ------------------------------------------------------- Medical Visit Records

public class MedicalVisit
{
    [Key] public string VisitId { get; set; } = "";
    public string? AppointmentId { get; set; }          // null = walk-in without a booking
    public string PatientId { get; set; } = "";
    public string DoctorId { get; set; } = "";
    public DateTime VisitDate { get; set; }
    [Required(ErrorMessage = "Enter the patient's symptoms.")]
    [MaxLength(1000)]
    [RegularExpression(@"^(?=[\s\S]{2,}$)(?=[\s\S]*[A-Za-z])[\s\S]*$", ErrorMessage = "Enter at least 2 characters and include at least one letter.")]
    public string? Symptoms { get; set; }

    [Required(ErrorMessage = "Enter the diagnosis.")]
    [MaxLength(1000)]
    [RegularExpression(@"^(?=[\s\S]{2,}$)(?=[\s\S]*[A-Za-z])[\s\S]*$", ErrorMessage = "Enter at least 2 characters and include at least one letter.")]
    public string? Diagnosis { get; set; }

    [MaxLength(1000)]
    [RegularExpression(@"^(?=[\s\S]{2,}$)(?=[\s\S]*[A-Za-z])[\s\S]*$", ErrorMessage = "Enter at least 2 characters and include at least one letter.")]
    public string? Treatment { get; set; }

    public DateOnly? FollowUpDate { get; set; }

    [MaxLength(2000)]
    [RegularExpression(@"^(?=[\s\S]{2,}$)(?=[\s\S]*[A-Za-z])[\s\S]*$", ErrorMessage = "Enter at least 2 characters and include at least one letter.")]
    public string? Notes { get; set; }
    public string CreatedByUserId { get; set; } = "";
    public DateTime? UpdatedAt { get; set; }
    public bool IsDeleted { get; set; }

    public Appointment? Appointment { get; set; }
    public Patient? Patient { get; set; }
    public Doctor? Doctor { get; set; }
    public List<Prescription> Prescriptions { get; set; } = new();
}

// ------------------------------------------------------------------ Drugs






// --------------------------------------------------------------- Payments

public static class InvoiceStatus
{
    public const string Unpaid = "Unpaid", PartiallyPaid = "PartiallyPaid", Paid = "Paid", Cancelled = "Cancelled";
    public static readonly string[] All = { Unpaid, PartiallyPaid, Paid, Cancelled };
}

public static class PaymentStatus
{
    public const string Pending = "Pending", Successful = "Successful", Failed = "Failed", Refunded = "Refunded", Cancelled = "Cancelled";
    public static readonly string[] All = { Pending, Successful, Failed, Refunded, Cancelled };
    public static readonly string[] Methods = { "Cash", "Card", "FPX", "EWallet", "Panel" };
}

public static class InvoiceItemType
{
    public const string Consultation = "Consultation", Drug = "Drug", Other = "Other";
    public static readonly string[] All = { Consultation, Drug, Other };
}

public class Invoice
{
    public string InvoiceId { get; set; } = "";
    [MaxLength(30)] public string InvoiceNo { get; set; } = "";  // e.g. INV-2026-000123
    public string VisitId { get; set; } = "";
    public string PatientId { get; set; } = "";
    public decimal Subtotal { get; set; }
    public decimal Discount { get; set; }
    public decimal TotalAmount { get; set; }
    [Column(TypeName = "char(3)")] public string Currency { get; set; } = "MYR";
    [MaxLength(20)] public string Status { get; set; } = InvoiceStatus.Unpaid;
    public DateTime IssuedAt { get; set; }
    public bool IsDeleted { get; set; }

    public MedicalVisit? Visit { get; set; }
    public Patient? Patient { get; set; }
    public List<InvoiceItem> Items { get; set; } = new();
    public List<Payment> Payments { get; set; } = new();
}

public class InvoiceItem
{
    public string InvoiceItemId { get; set; } = "";
    public string InvoiceId { get; set; } = "";
    [MaxLength(20)] public string ItemType { get; set; } = InvoiceItemType.Consultation;
    public string? PrescriptionId { get; set; }
    [MaxLength(200)] public string Description { get; set; } = "";
    public int Quantity { get; set; } = 1;
    public decimal UnitPrice { get; set; }            // copied at billing time so later price changes don't alter old bills
    public decimal LineTotal { get; private set; }    // calculated by SQL Server (Quantity * UnitPrice) - read only

    public Invoice? Invoice { get; set; }
    public Prescription? Prescription { get; set; }
}

public class Payment
{
    public string PaymentId { get; set; } = "";
    public string InvoiceId { get; set; } = "";
    public decimal Amount { get; set; }
    [MaxLength(20)] public string PaymentMethod { get; set; } = "Cash";
    [MaxLength(20)] public string Status { get; set; } = PaymentStatus.Pending;
    [MaxLength(100)] public string? TransactionRef { get; set; }   // reference from payment gateway
    [MaxLength(30)] public string? ReceiptNo { get; set; }
    public DateTime? PaidAt { get; set; }
    public string? RecordedByUserId { get; set; }        // staff for counter payments; null for online
    public bool IsDeleted { get; set; }

    public Invoice? Invoice { get; set; }
}

public class PaymentCancellationRequest
{
    [Key] public string RequestId { get; set; } = "";
    public string PaymentId { get; set; } = "";
    public string RequestedBy { get; set; } = "";              // UserId
    [MaxLength(500)] public string Reason { get; set; } = "";
    [MaxLength(500)] public string? RejectionReason { get; set; }
    [MaxLength(20)] public string Status { get; set; } = LeaveStatus.Pending;   // Pending | Approved | Rejected
    public string? ReviewedByUserId { get; set; }
    public DateTime CreatedAt { get; set; }
    public DateTime? ReviewedAt { get; set; }

    public Payment? Payment { get; set; }
}

// ----------------------------------------------------- Notifications + Audit

public class Notification
{
    public string NotificationId { get; set; } = "";
    public string UserId { get; set; } = "";
    [MaxLength(30)] public string Type { get; set; } = "";       // AppointmentReminder, Cancelled, Receipt, LowStock...
    [MaxLength(150)] public string Title { get; set; } = "";
    [MaxLength(1000)] public string Message { get; set; } = "";
    public bool IsRead { get; set; }
    public bool EmailSent { get; set; }
    public DateTime CreatedAt { get; set; }
}

public static class AuditAction
{
    public const string Create = "Create", Update = "Update", Delete = "Delete", Login = "Login", Export = "Export";
    public static readonly string[] All = { Create, Update, Delete, Login, Export };
}

public class AuditLog
{
    [Key] public string AuditId { get; set; } = "";
    public string? UserId { get; set; }
    [MaxLength(20)] public string Action { get; set; } = "";
    [MaxLength(50)] public string TableName { get; set; } = "";
    public string? RecordId { get; set; }
    public string? OldValues { get; set; }            // JSON snapshot (NVARCHAR(MAX))
    public string? NewValues { get; set; }
    public DateTime CreatedAt { get; set; }
}



