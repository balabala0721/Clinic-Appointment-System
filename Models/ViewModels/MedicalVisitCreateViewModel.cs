using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models.ViewModels;

public class MedicalVisitCreateViewModel
{
    public string AppointmentId { get; set; } = "";

    [Required(ErrorMessage = "Enter the patient's symptoms.")]
    [StringLength(1000)]
    [RegularExpression(@"^(?=[\s\S]{2,}$)(?=[\s\S]*[A-Za-z])[\s\S]*$", ErrorMessage = "Enter at least 2 characters and include at least one letter.")]
    public string? Symptoms { get; set; }

    [Required(ErrorMessage = "Enter the diagnosis.")]
    [StringLength(1000)]
    [RegularExpression(@"^(?=[\s\S]{2,}$)(?=[\s\S]*[A-Za-z])[\s\S]*$", ErrorMessage = "Enter at least 2 characters and include at least one letter.")]
    public string? Diagnosis { get; set; }

    [StringLength(1000)]
    [RegularExpression(@"^(?=[\s\S]{2,}$)(?=[\s\S]*[A-Za-z])[\s\S]*$", ErrorMessage = "Enter at least 2 characters and include at least one letter.")]
    public string? Treatment { get; set; }

    public DateOnly? FollowUpDate { get; set; }

    [StringLength(2000)]
    [RegularExpression(@"^(?=[\s\S]{2,}$)(?=[\s\S]*[A-Za-z])[\s\S]*$", ErrorMessage = "Enter at least 2 characters and include at least one letter.")]
    public string? Notes { get; set; }

    public List<PrescriptionInputViewModel> Prescriptions { get; set; } = new();
}

public class PrescriptionInputViewModel
{
    public string? PrescriptionId { get; set; }

    [StringLength(11)]
    public string? DrugId { get; set;}

    [StringLength(50)]
    public string? Dosage { get; set; }

    [StringLength(50)]
    public string? Frequency { get; set; }

    [Range(1, int.MaxValue)]
    public int? DurationDays { get; set; }

    [Range(1, int.MaxValue)]
    public int? Quantity { get; set; }

    [StringLength(300)]
    public string? Instructions { get; set; }
}
