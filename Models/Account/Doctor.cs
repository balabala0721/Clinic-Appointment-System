using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace ClinicSystem.Models.Account
{
    public class Specialisation
    {
        [Key]
        public string SpecialisationId { get; set; } = "";

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = " ";
        public ICollection<Doctor> Doctors { get; set; }
    = new List<Doctor>();
    }

    public class Doctor
    {
        [Key]
        public string DoctorId { get; set; } = " ";

        [Required]
        public string UserId { get; set; } = "";

        [Required]
        [MaxLength(150)]
        public List<string> Qualifications { get; set; } = new();

        [Required]
        [Range(0, 99)]
        public int YearsOfExperience { get; set; }

        [Required]
        [Precision(4, 2)]
        public decimal ConsultationFee { get; set; }

        public string? Bio { get; set; }

        [Required]
        public string SpecialisationId { get; set; } = "";

        public Specialisation Specialisation { get; set; }

        public User User { get; set; } = null!;
    }
}
