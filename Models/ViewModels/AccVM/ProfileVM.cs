using ClinicSystem.Models.Account;

namespace ClinicSystem.Models.ViewModels.AccVM
{
    // Views/Profile/Index: the signed-in user plus their patient or doctor details (whichever exists).
    public class ProfileVM
    {
        public User User { get; set; } = null!;
        public Patient? Patient { get; set; }
        public Doctor? Doctor { get; set; }
    }
}
