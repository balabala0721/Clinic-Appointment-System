using ClinicSystem.Models.Account;
using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models.ViewModels.ProfileVM
{
    public class AccProfileViewVM
    {
        // Users
        public string UserId { get; set; } = "";

        [Display(Name = "Full Name")]
        public string FullName { get; set; } = " ";

        [Display(Name = "Email")]
        [DataType(DataType.EmailAddress)]
        public string Email { get; set; } = " ";

        [Display(Name = "Phone Number")]
        [DataType(DataType.PhoneNumber)]
        public string? PhoneNo { get; set; }

        [Display(Name = "Role")]
        public Role Role { get; set; }

        [Display(Name = "Profile Photo")]
        [DataType(DataType.ImageUrl)]
        public string? PhotoUrl { get; set; }


        // Patients
        [Display(Name = "Id Type")]
        [EnumDataType(typeof(IdType))]
        public IdType? IdType { get; set; }

        [Display(Name = "Id Number")]
        public string IdNumber { get; set; } = " ";

        [Display(Name = "Gender")]
        [EnumDataType(typeof(Gender))]
        public Gender? Gender { get; set; }

        [Display(Name = "Date of Birth")]
        [DataType(DataType.Date)]
        public DateOnly? DateOfBirth { get; set; }

        [Display(Name = "Emergency Contact Name")]
        public string? EmergencyContactName { get; set; }

        [Display(Name = "Emergency Contact Phone")]
        public string? EmergencyContactPhone { get; set; }

        [Display(Name = "Nationality")]
        [EnumDataType(typeof(Nationality))]
        public Nationality? Nationality { get; set; }

        [Display(Name = "Address")]
        [DataType(DataType.MultilineText)]
        public string? Address { get; set; }


        // Doctors
        [Display(Name = "Specialisation*")]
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
