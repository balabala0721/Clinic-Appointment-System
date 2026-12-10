using ClinicSystem.Models.Entities;

namespace ClinicSystem.Models.ViewModels;

public class MedicalVisitEditViewModel : MedicalVisit
{
    public List<PrescriptionInputViewModel> Prescriptions { get; set; } = new();
}
