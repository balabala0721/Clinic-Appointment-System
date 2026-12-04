using ClinicSystem.Data;
using ClinicSystem.Models.Entities;
using ClinicSystem.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace ClinicSystem.Services
{
    public class MedicalVisitService
    {
        private readonly ClinicDbContext _context;

        public MedicalVisitService(ClinicDbContext context)
        {
            _context = context;
        }

        // =========================================================
        // GET APPOINTMENTS THAT A DOCTOR CAN USE TO CREATE A VISIT
        // =========================================================
        public async Task<List<Appointment>> GetDoctorAppointmentsForVisitAsync(
            string doctorId)
        {
            return await _context.Appointments
                .Include(a => a.Patient)
                .Where(a =>
                    a.DoctorId == doctorId &&
                    (
                        a.Status == AppointmentStatus.Confirmed ||
                        a.Status == AppointmentStatus.CheckedIn ||
                        a.Status == AppointmentStatus.Completed
                    ) &&
                    !_context.MedicalVisits
                        .Any(v =>
                            v.AppointmentId == a.AppointmentId &&
                            !v.IsDeleted)
                )
                .OrderByDescending(a => a.AppointmentDate)
                .ThenBy(a => a.StartTime)
                .ToListAsync();
        }


        public async Task<List<Drug>> GetActiveDrugsAsync()
        {
            return await _context.Drugs
                .Where(drug => drug.IsActive && drug.StockQuantity > 0)
                .OrderBy(drug => drug.DrugName)
                .ToListAsync();
        }

        public async Task<(bool Success, string? Error)> FillAsync(
            string visitId,
            MedicalVisitCreateViewModel model,
            IReadOnlyCollection<Prescription> prescriptions,
            string doctorId)
        {
            var record = await _context.MedicalVisits
                .Include(visit => visit.Prescriptions)
                .FirstOrDefaultAsync(visit =>
                    visit.VisitId == visitId &&
                    visit.DoctorId == doctorId &&
                    !visit.IsDeleted);

            if (record == null)
            {
                return (false, "Medical visit record not found.");
            }

            if (record.AppointmentId != null)
            {
                var appointmentStatus = await _context.Appointments
                    .Where(appointment => appointment.AppointmentId == record.AppointmentId)
                    .Select(appointment => appointment.Status)
                    .FirstOrDefaultAsync();
                if (appointmentStatus != AppointmentStatus.Confirmed &&
                    appointmentStatus != AppointmentStatus.CheckedIn &&
                    appointmentStatus != AppointmentStatus.Completed)
                {
                    return (false, "This appointment is not active for a medical visit.");
                }
            }

            if (record.Prescriptions.Count > 0 && prescriptions.Count > 0)
            {
                return (false, "Prescriptions have already been saved for this visit. Update the visit without adding them again.");
            }

            var requestedQuantities = prescriptions
                .GroupBy(prescription => prescription.DrugId)
                .ToDictionary(group => group.Key, group => group.Sum(prescription => prescription.Quantity));

            await using var transaction = await _context.Database.BeginTransactionAsync();
            foreach (var (drugId, quantity) in requestedQuantities)
            {
                var updatedRows = await _context.Drugs
                    .Where(drug => drug.DrugID == drugId &&
                                   drug.IsActive &&
                                   drug.StockQuantity >= quantity)
                    .ExecuteUpdateAsync(updates => updates
                        .SetProperty(drug => drug.StockQuantity, drug => drug.StockQuantity - quantity));

                if (updatedRows != 1)
                {
                    await transaction.RollbackAsync();
                    return (false, "Insufficient stock for one or more selected drugs.");
                }
            }

            record.Symptoms = model.Symptoms;
            record.Diagnosis = model.Diagnosis;
            record.Treatment = model.Treatment;
            record.FollowUpDate = model.FollowUpDate;
            record.Notes = model.Notes;
            record.UpdatedAt = DateTime.UtcNow;

            foreach (var prescription in prescriptions)
            {
                prescription.VisitId = record.VisitId;
                record.Prescriptions.Add(prescription);
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return (true, null);
        }


        // =========================================================
        // CREATE MEDICAL VISIT RECORD AND PRESCRIPTIONS
        // =========================================================
        public async Task<(MedicalVisit? Record, string? Error)> CreateAsync(
            MedicalVisit record,
            IReadOnlyCollection<Prescription> prescriptions,
            string doctorId,
            string createdByUserId)
        {
            // Appointment is required for your normal visit flow
            if (string.IsNullOrWhiteSpace(record.AppointmentId))
            {
                return (null, null);
            }

            // Find appointment
            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a =>
                    a.AppointmentId == record.AppointmentId);

            if (appointment == null)
            {
                return (null, null);
            }

            // Make sure this appointment belongs to the logged-in doctor
            if (appointment.DoctorId != doctorId)
            {
                return (null, null);
            }

            // Only allow valid appointment statuses
            if (appointment.Status != AppointmentStatus.Confirmed &&
                appointment.Status != AppointmentStatus.CheckedIn &&
                appointment.Status != AppointmentStatus.Completed)
            {
                return (null, null);
            }

            // Prevent duplicate medical visit records
            var existingRecord = await _context.MedicalVisits
                .AnyAsync(v =>
                    v.AppointmentId == appointment.AppointmentId &&
                    !v.IsDeleted);

            if (existingRecord)
            {
                return (null, null);
            }

            var requestedQuantities = prescriptions
                .GroupBy(prescription => prescription.DrugId)
                .ToDictionary(group => group.Key, group => group.Sum(prescription => prescription.Quantity));

            await using var transaction = await _context.Database.BeginTransactionAsync();
            foreach (var (drugId, quantity) in requestedQuantities)
            {
                var updatedRows = await _context.Drugs
                    .Where(drug => drug.DrugID == drugId &&
                                   drug.IsActive &&
                                   drug.StockQuantity >= quantity)
                    .ExecuteUpdateAsync(updates => updates
                        .SetProperty(drug => drug.StockQuantity, drug => drug.StockQuantity - quantity));

                if (updatedRows != 1)
                {
                    await transaction.RollbackAsync();
                    return (null, "Insufficient stock for one or more selected drugs. Reduce the prescription quantity or choose another drug.");
                }
            }

            // Automatically obtain patient and doctor
            record.PatientId = appointment.PatientId;
            record.DoctorId = appointment.DoctorId;

            // Visit date is generated by the system
            record.VisitDate = DateTime.Now;

            record.CreatedByUserId = createdByUserId;
            record.IsDeleted = false;
            record.Prescriptions = prescriptions.ToList();
            foreach (var prescription in record.Prescriptions)
            {
                prescription.Visit = record;
            }

            _context.MedicalVisits.Add(record);

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return (record, null);
        }


        // =========================================================
        // GET ONE RECORD
        // =========================================================
        public async Task<MedicalVisit?> GetByIdAsync(string visitId)
        {
            return await _context.MedicalVisits
                .Include(v => v.Appointment)
                .Include(v => v.Patient)
                .Include(v => v.Doctor)
                .Include(v => v.Prescriptions)
                    .ThenInclude(p => p.Drug)
                .FirstOrDefaultAsync(v =>
                    v.VisitId == visitId &&
                    !v.IsDeleted);
        }


        // =========================================================
        // GET ALL RECORDS
        // =========================================================
        public async Task<List<MedicalVisit>> GetAllAsync()
        {
            return await _context.MedicalVisits
                .Include(v => v.Appointment)
                .Include(v => v.Patient)
                .Include(v => v.Doctor)
                .Include(v => v.Prescriptions)
                    .ThenInclude(p => p.Drug)
                .Where(v => !v.IsDeleted)
                .OrderByDescending(v => v.VisitDate)
                .ToListAsync();
        }


        // =========================================================
        // GET PATIENT RECORDS
        // =========================================================
        public async Task<List<MedicalVisit>> GetByPatientIdAsync(
            string patientId)
        {
            return await _context.MedicalVisits
                .Include(v => v.Appointment)
                .Include(v => v.Patient)
                .Include(v => v.Doctor)
                .Include(v => v.Prescriptions)
                    .ThenInclude(p => p.Drug)
                .Where(v =>
                    v.PatientId == patientId &&
                    !v.IsDeleted)
                .OrderByDescending(v => v.VisitDate)
                .ToListAsync();
        }


        // =========================================================
        // GET DOCTOR RECORDS
        // =========================================================
        public async Task<List<MedicalVisit>> GetByDoctorIdAsync(
            string doctorId)
        {
            return await _context.MedicalVisits
                .Include(v => v.Patient)
                .Include(v => v.Doctor)
                .Include(v => v.Appointment)
                .Include(v => v.Prescriptions)
                    .ThenInclude(p => p.Drug)
                .Where(v =>
                    v.DoctorId == doctorId &&
                    !v.IsDeleted)
                .OrderByDescending(v => v.VisitDate)
                .ToListAsync();
        }


        // =========================================================
        // UPDATE
        // =========================================================
        public async Task<bool> UpdateAsync(
            string visitId,
            MedicalVisit updatedRecord)
        {
            var record = await _context.MedicalVisits
                .FirstOrDefaultAsync(v =>
                    v.VisitId == visitId &&
                    !v.IsDeleted);

            if (record == null)
            {
                return false;
            }

            record.Symptoms = updatedRecord.Symptoms;
            record.Diagnosis = updatedRecord.Diagnosis;
            record.Treatment = updatedRecord.Treatment;
            record.Notes = updatedRecord.Notes;
            record.FollowUpDate = updatedRecord.FollowUpDate;

            record.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return true;
        }


        // =========================================================
        // SOFT DELETE
        // =========================================================
        public async Task<bool> DeleteAsync(string visitId)
        {
            var record = await _context.MedicalVisits
                .FirstOrDefaultAsync(v =>
                    v.VisitId == visitId &&
                    !v.IsDeleted);

            if (record == null)
            {
                return false;
            }

            record.IsDeleted = true;
            record.UpdatedAt = DateTime.Now;

            await _context.SaveChangesAsync();

            return true;
        }
    }
}