using ClinicSystem.Models.Entities;

namespace ClinicSystem.Models.ViewModels;

public class PaymentHistoryViewModel
{
    public List<Invoice> Invoices { get; set; } = new();
    public List<Notification> NewBillNotifications { get; set; } = new();
}
