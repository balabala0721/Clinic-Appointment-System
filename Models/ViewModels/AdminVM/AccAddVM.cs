using ClinicSystem.Models.Account;
using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models.ViewModels.AdminVM
{
    public class AccAddVM
    {
        // Users
        [Display(Name = "Full Name*")]
        [Required(ErrorMessage = "Full Name is required.")]
        [RegularExpression(@"^[a-zA-Z\s]+$", ErrorMessage = "Full Name can only contain letters and spaces.")]
        [StringLength(100, MinimumLength = 5, ErrorMessage = "Full Name must be between 5 and 100 characters.")]
        public string FullName { get; set; } = " ";

        [Display(Name = "Email*")]
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid email address.")]
        [DataType(DataType.EmailAddress)]
        public string Email { get; set; } = " ";

        [Display(Name = "Phone Number (optional)")]
        [Phone(ErrorMessage = "Invalid phone number.")]
        [DataType(DataType.PhoneNumber)]
        [RegularExpression(@"^(\+?6?01[0-46-9]\d{7,8})$", ErrorMessage = "Invalid phone number.")]
        public string? PhoneNo { get; set; }

        [Display(Name = "Password*")]
        [Required(ErrorMessage = "Password is required.")]
        [RegularExpression(@"^(?=.*[a-z])(?=.*[A-Z])(?=.*\d)(?=.*[@$!%*?&])[A-Za-z\d@$!%*?&]{8,}$", 
            ErrorMessage = "Password must contain at least one uppercase letter (A-Z), " +
            "one lowercase letter (a-z), one digit (0-9), and one special character(@$!%*?& ).")]
        [StringLength(20, MinimumLength = 8, ErrorMessage = "Password must be between 8 and 20 characters.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = " ";

        [Display(Name = "Confirm Password*")]
        [Required(ErrorMessage = "Confirm Password is required.")]
        [Compare("Password", ErrorMessage = "Password do not matchs.")]
        [DataType(DataType.Password)]
        public string ConfirmPassword { get; set; } = " ";

        [Display(Name = "Role*")]
        [Required(ErrorMessage = "Role is required.")]
        [EnumDataType(typeof(Role))]
        public Role Role { get; set; }

        [Display(Name = "Profile Photo")]
        [DataType(DataType.ImageUrl)]
        public IFormFile? PhotoUrl { get; set; }


        // Patients
        [Display(Name = "Id Type*")]
        [Required(ErrorMessage = "Id Type is required.")]
        [EnumDataType(typeof(IdType))]
        public IdType? IdType { get; set; }

        [Display(Name = "Id Number*")]
        [Required(ErrorMessage = "Id Number is required.")]
        public string IdNumber { get; set; } = " ";

        [Display(Name = "Gender*")]
        [Required(ErrorMessage = "Gender is required.")]
        [EnumDataType(typeof(Gender))]
        public Gender? Gender { get; set; }

        [Display(Name = "Date of Birth")]
        [DataType(DataType.Date)]
        public DateOnly? DateOfBirth { get; set; }

        [Display(Name = "Emergency Contact Name (optional)")]
        [StringLength(100, MinimumLength = 5, ErrorMessage = "Name must be between 5 and 100 characters.")]
        [RegularExpression(@"^[a-zA-Z\s]+$", ErrorMessage = "Name can only contains letters and spaces.")]
        public string? EmergencyContactName { get; set; }

        [Display(Name = "Emergency Contact Phone (optional)")]
        [RegularExpression(@"^(\+?6?01[0-46-9]\d{7,8})$", ErrorMessage = "Invalid phone.")]
        public string? EmergencyContactPhone { get; set; }

        [Display(Name = "Nationality*")]
        [Required(ErrorMessage = "Nationality is required.")]
        [EnumDataType(typeof(Nationality))]
        public Nationality? Nationality { get; set; }

        [Display(Name = "Address")]
        [DataType(DataType.MultilineText)]
        public string? Address { get; set; }

        // Doctors
        // Checked in UsersManagementController.Add (required for doctors only)
        [Display(Name = "Specialisation*")]
        public string? SpecialisationId { get; set; }

        [Display(Name = "Qualifications*")]
        [Required(ErrorMessage = "Qualifications is required and at least one qualification.")]
        public List<string> Qualifications { get; set; } = new();

        [Display(Name = "Years Of Experience*")]
        [Required(ErrorMessage = " Years of experience is required.")]
        [Range(1, 30, ErrorMessage = "Years of experience must be between 1 and 30.")]
        public int YearsOfExperience { get; set; }

        [Display(Name = "Consultation Fee (RM)*")]
        [Required(ErrorMessage = "Consultation Fee is required.")]
        public decimal ConsultationFee { get; set; }

        [Display(Name = "Bio")]
        [DataType(DataType.MultilineText)]
        [StringLength(500, ErrorMessage = "Bio can only contains 500 characters.")]
        public string? Bio { get; set; }
    }
}
