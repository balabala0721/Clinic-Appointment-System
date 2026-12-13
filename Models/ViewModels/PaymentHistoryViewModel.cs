using ClinicSystem.Models.Entities;

namespace ClinicSystem.Models.ViewModels;

public class PaymentHistoryViewModel
{
    public List<Invoice> Invoices { get; set; } = new();
    public List<Notification> NewBillNotifications { get; set; } = new();
    public HashSet<string> PaymentsWithActiveCancellationRequests { get; set; } = new(StringComparer.Ordinal);
}
