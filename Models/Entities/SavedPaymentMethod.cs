using System.ComponentModel.DataAnnotations;
using ClinicSystem.Models.Account;

namespace ClinicSystem.Models.Entities;

public class SavedPaymentMethod
{
    [Key]
    public string SavedPaymentMethodId { get; set; } = "";

    [Required]
    public string PatientId { get; set; } = "";

    [Required, MaxLength(100)]
    public string PaymentMethodId { get; set; } = "";

    [Required, MaxLength(20)]
    public string CardBrand { get; set; } = "";

    [Required, MinLength(4), MaxLength(4)]
    public string LastFour { get; set; } = "";

    public int ExpiryMonth { get; set; }
    public int ExpiryYear { get; set; }
    public DateTime CreatedAt { get; set; }

    public Patient? Patient { get; set; }
}
