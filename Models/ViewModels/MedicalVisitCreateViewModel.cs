using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models.ViewModels;

public class MedicalVisitCreateViewModel
{
    public string AppointmentId { get; set; } = "";

    [StringLength(1000)]
    public string? Symptoms { get; set; }

    [StringLength(1000)]
    public string? Diagnosis { get; set; }

    [StringLength(1000)]
    public string? Treatment { get; set; }

    public DateOnly? FollowUpDate { get; set; }

    [StringLength(2000)]
    public string? Notes { get; set; }

    public List<PrescriptionInputViewModel> Prescriptions { get; set; } = new();
}

public class PrescriptionInputViewModel
{
    [StringLength(11)]
    public string? DrugId { get; set; }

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
