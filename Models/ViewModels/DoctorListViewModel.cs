using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models.ViewModels
{
    public class DoctorListViewModel
    {
        [Display(Name = "Specialisation")]
        public string? SpecialisationId { get; set; }

        [Display(Name = "Qualifications")]
        public List<string> Qualifications { get; set; } = new();

        [Display(Name = "Years Of Experience")]
        public int YearsOfExperience { get; set; }

        [Display(Name = "Consultation Fee (RM)")]
        public decimal ConsultationFee { get; set; }

        [Display(Name = "Bio")]
        [DataType(DataType.MultilineText)]
        public string? Bio { get; set; }

    }
}
