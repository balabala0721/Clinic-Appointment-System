using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models.ViewModels.AccVM
{
    public class AccLoginVM
    {
        [Display(Name = "Email")]
        [Required(ErrorMessage = "Email is required.")]
        [EmailAddress(ErrorMessage = "Invalid email address.")]
        [DataType(DataType.EmailAddress)]
        public string Email { get; set; } = "";

        [Display(Name = "Password")]
        [Required(ErrorMessage = "Password is required.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = "";
        public string RecaptchaSiteKey { get; set; } = "";
    }
}
