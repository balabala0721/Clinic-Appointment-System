using ClinicSystem.Models.Entities;

namespace ClinicAppointmentSystem.Models;

/// <summary>The medical record of one visit (one record per appointment).</summary>
public class MedicalVisit
{
    public int Id { get; set; }

    public int AppointmentId { get; set; }
    public Appointment Appointment { get; set; } = null!;

    // Denormalised from the appointment so a patient's history is a single indexed query.
    public int PatientId { get; set; }
    public int DoctorId { get; set; }

    public string Symptoms { get; set; } = string.Empty;
    public string Diagnosis { get; set; } = string.Empty;
    public string? Treatment { get; set; }
    public string? Prescription { get; set; }
    public string? Notes { get; set; }

    // Vitals
    public string? BloodPressure { get; set; }   // e.g. "120/80"
    public decimal? TemperatureC { get; set; }
    public decimal? WeightKg { get; set; }
    public int? PulseBpm { get; set; }

    public DateTime? FollowUpDate { get; set; }

    public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
    public DateTime? UpdatedAt { get; set; }

    // Soft delete: medical records are never physically removed.
    public bool IsDeleted { get; set; }
    public DateTime? DeletedAt { get; set; }
}
