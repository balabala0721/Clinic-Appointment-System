
using System.ComponentModel.DataAnnotations;

namespace ClinicSystem.Models.ViewModels
{
    public class GenerateReportViewModel : IValidatableObject
    {
        [Required(ErrorMessage = "Please select a report type.")]
        public string ReportType { get; set; } = "";

        [Required(ErrorMessage = "Start date is required.")]
        [DataType(DataType.Date)]
        public DateTime StartDate { get; set; } = DateTime.Today;

        [Required(ErrorMessage = "End date is required.")]
        [DataType(DataType.Date)]
        public DateTime EndDate { get; set; } = DateTime.Today;

        public string? AppointmentDoctorId { get; set; }

        public string? AppointmentPatientId { get; set; }

        public string? AppointmentStatus { get; set; }

        public string? DrugCategory { get; set; }

        [Range(typeof(decimal), "0", "99999999.99", ErrorMessage = "Enter a minimum price between RM 0.00 and RM 99,999,999.99.")]
        public decimal? DrugMinPrice { get; set; }

        [Range(typeof(decimal), "0", "99999999.99", ErrorMessage = "Enter a maximum price between RM 0.00 and RM 99,999,999.99.")]
        public decimal? DrugMaxPrice { get; set; }

        public string? DrugMedicalUses { get; set; }

        public string? DrugStockAvailability { get; set; }

        public IEnumerable<ValidationResult> Validate(
            ValidationContext validationContext)
        {
            if (StartDate.Date > EndDate.Date)
            {
                yield return new ValidationResult(
                    "Start date cannot be later than end date.",
                    new[] { nameof(StartDate), nameof(EndDate) }
                );
            }

            if (DrugMinPrice.HasValue && DrugMaxPrice.HasValue && DrugMinPrice > DrugMaxPrice)
            {
                yield return new ValidationResult(
                    "Minimum drug price cannot be greater than maximum price.",
                    new[] { nameof(DrugMinPrice), nameof(DrugMaxPrice) }
                );
            }
        }
    }
}
