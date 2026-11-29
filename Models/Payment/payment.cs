using ClinicSystem.Models.Entities;

namespace ClinicAppointmentSystem.Models;

public enum PaymentMethod { Cash, Card, EWallet, OnlineBanking }

public enum PaymentStatus { Pending, Paid, Refunded, Cancelled }

public class Payment
{
    public int Id { get; set; }

    public int AppointmentId { get; set; }
    public Appointment Appointment { get; set; } = null!;

    // Charges
    public decimal ConsultationFee { get; set; }
    public decimal MedicationFee { get; set; }
    public decimal OtherCharges { get; set; }
    public decimal Discount { get; set; }
    public decimal TotalAmount { get; set; }

    public PaymentStatus Status { get; set; } = PaymentStatus.Pending;
    public PaymentMethod? Method { get; set; }

    /// <summary>Card slip / transaction / e-wallet reference. Required for non-cash payments.</summary>
    public string? ReferenceNo { get; set; }

    /// <summary>Generated when the payment is paid, e.g. RCP-20261125-0001.</summary>
    public string? ReceiptNo { get; set; }

    public string? Notes { get; set; }
    public string? RefundReason { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? PaidAt { get; set; }
    public DateTime? RefundedAt { get; set; }
}
