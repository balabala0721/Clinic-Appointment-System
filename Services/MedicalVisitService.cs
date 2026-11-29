
using ClinicSystem.Data;
using ClinicSystem.Models.Entities;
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

        // CREATE
        public async Task<MedicalVisit?> CreateAsync(
            MedicalVisit record, int createdByUserId)
        {
            // Check whether this appointment exists
            if (record.AppointmentId.HasValue)
            {
                var appointment = await _context.Appointments
                    .FindAsync(record.AppointmentId.Value);

                if (appointment == null)
                {
                    return null;
                }

                // Prevent duplicate medical visit records
                var existingRecord = await _context.MedicalVisits
                    .AnyAsync(r =>
                        r.AppointmentId == record.AppointmentId);

                if (existingRecord)
                {
                    return null;
                }

                // Get patient and doctor information from appointment
                record.PatientId = appointment.PatientId;
                record.DoctorId = appointment.DoctorId;
            }
            else
            {
                // Walk-in visits must have patient and doctor IDs
                if (record.PatientId <= 0 || record.DoctorId <= 0)
                {
                    return null;
                }
            }

            record.CreatedByUserId = createdByUserId;
            record.VisitDate = DateTime.UtcNow;
            record.IsDeleted = false;

            _context.MedicalVisits.Add(record);

            await _context.SaveChangesAsync();

            return record;
        }

        // GET BY ID
        public async Task<MedicalVisit?> GetByIdAsync(int visitId)
        {
            return await _context.MedicalVisits
                .Include(r => r.Appointment)
                .Include(r => r.Patient)
                .Include(r => r.Doctor)
                .Include(r => r.Prescriptions)
                .FirstOrDefaultAsync(r =>
                    r.VisitId == visitId && !r.IsDeleted);
        }

        // GET ALL RECORDS
        public async Task<List<MedicalVisit>> GetAllAsync()
        {
            return await _context.MedicalVisits
                .Include(r => r.Appointment)
                .Include(r => r.Patient)
                .Include(r => r.Doctor)
                .Where(r => !r.IsDeleted)
                .OrderByDescending(r => r.VisitDate)
                .ToListAsync();
        }

        // GET RECORDS BY PATIENT
        public async Task<List<MedicalVisit>> GetByPatientIdAsync(
            int patientId)
        {
            return await _context.MedicalVisits
                .Include(r => r.Appointment)
                .Include(r => r.Patient)
                .Include(r => r.Doctor)
                .Where(r =>
                    r.PatientId == patientId && !r.IsDeleted)
                .OrderByDescending(r => r.VisitDate)
                .ToListAsync();
        }

        // UPDATE
        public async Task<bool> UpdateAsync(
            int visitId, MedicalVisit updatedRecord)
        {
            var record = await _context.MedicalVisits
                .FirstOrDefaultAsync(r =>
                    r.VisitId == visitId && !r.IsDeleted);

            if (record == null)
            {
                return false;
            }

            record.Symptoms = updatedRecord.Symptoms;
            record.Diagnosis = updatedRecord.Diagnosis;
            record.Treatment = updatedRecord.Treatment;
            record.Notes = updatedRecord.Notes;
            record.FollowUpDate = updatedRecord.FollowUpDate;

            record.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return true;
        }

        // DELETE (SOFT DELETE)
        public async Task<bool> DeleteAsync(int visitId)
        {
            var record = await _context.MedicalVisits
                .FirstOrDefaultAsync(r =>
                    r.VisitId == visitId && !r.IsDeleted);

            if (record == null)
            {
                return false;
            }

            // Mark as deleted instead of removing from database
            record.IsDeleted = true;
            record.UpdatedAt = DateTime.UtcNow;

            await _context.SaveChangesAsync();

            return true;
        }

        // SEARCH BY PATIENT ID AND VISIT DATE
        public async Task<List<MedicalVisit>> SearchAsync(
            int? patientId,
            DateTime? visitDate)
        {
            var query = _context.MedicalVisits
                .Include(r => r.Patient)
                .Include(r => r.Doctor)
                .Include(r => r.Appointment)
                .Where(r => !r.IsDeleted)
                .AsQueryable();

            if (patientId.HasValue)
            {
                query = query.Where(r =>
                    r.PatientId == patientId.Value);
            }

            if (visitDate.HasValue)
            {
                DateTime startDate = visitDate.Value.Date;
                DateTime endDate = startDate.AddDays(1);

                query = query.Where(r =>
                    r.VisitDate >= startDate &&
                    r.VisitDate < endDate);
            }

            return await query
                .OrderByDescending(r => r.VisitDate)
                .ToListAsync();
        }

        // GET RECORDS BY DOCTOR
        public async Task<List<MedicalVisit>> GetByDoctorIdAsync(int doctorId)
        {
            return await _context.MedicalVisits
                .Include(r => r.Patient)
                .Include(r => r.Doctor)
                .Include(r => r.Appointment)
                .Where(r => r.DoctorId == doctorId && !r.IsDeleted)
                .OrderByDescending(r => r.VisitDate)
                .ToListAsync();
        }
    }
}
