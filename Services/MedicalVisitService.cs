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
            var billingError = await SyncPrescriptionInvoiceAsync(record);
            if (billingError != null)
            {
                await transaction.RollbackAsync();
                return (false, billingError);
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
            var billingError = await SyncPrescriptionInvoiceAsync(record);
            if (billingError != null)
            {
                await transaction.RollbackAsync();
                return (null, billingError);
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();

            return (record, null);
        }


        public async Task<(MedicalVisit? Record, string? Error)> CreateForAdminAsync(
            MedicalVisit record,
            string createdByUserId)
        {
            Appointment? appointment = null;
            if (!string.IsNullOrWhiteSpace(record.AppointmentId))
            {
                appointment = await _context.Appointments
                    .FirstOrDefaultAsync(item => item.AppointmentId == record.AppointmentId);

                if (appointment == null)
                {
                    return (null, "The selected booking could not be found.");
                }

                if (AppointmentStatus.ReleasesSlot.Contains(appointment.Status))
                {
                    return (null, "A visit record cannot be created for a cancelled or missed booking.");
                }

                if (await _context.MedicalVisits.AnyAsync(visit => visit.AppointmentId == appointment.AppointmentId))
                {
                    return (null, "A medical visit record already exists for this booking.");
                }

                record.PatientId = appointment.PatientId;
                record.DoctorId = appointment.DoctorId;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(record.PatientId) ||
                    !await _context.Patients.AnyAsync(patient => patient.PatientId == record.PatientId))
                {
                    return (null, "Select a valid patient.");
                }

                if (string.IsNullOrWhiteSpace(record.DoctorId) ||
                    !await _context.Doctors.AnyAsync(doctor => doctor.DoctorId == record.DoctorId))
                {
                    return (null, "Select a valid doctor.");
                }
            }

            record.VisitDate = DateTime.UtcNow;
            record.CreatedByUserId = createdByUserId;
            record.IsDeleted = false;
            record.Appointment = appointment;
            _context.MedicalVisits.Add(record);
            await _context.SaveChangesAsync();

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
        public Task<int> GetNewRecordCountByDoctorIdAsync(string doctorId) =>
            _context.MedicalVisits.CountAsync(visit =>
                visit.DoctorId == doctorId &&
                !visit.IsDeleted &&
                visit.UpdatedAt == null);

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
        public async Task<List<Drug>> GetDrugsForPrescriptionEditAsync() =>
            await _context.Drugs
                .AsNoTracking()
                .OrderBy(drug => drug.DrugName)
                .ToListAsync();

        public async Task<HashSet<string>> GetPrescriptionIdsReferencedByInvoicesAsync(string visitId)
        {
            var prescriptionIds = await _context.Prescriptions
                .Where(prescription => prescription.VisitId == visitId)
                .Select(prescription => prescription.PrescriptionId)
                .ToListAsync();

            var referencedIds = await _context.InvoiceItems
                .Where(item => item.PrescriptionId != null && prescriptionIds.Contains(item.PrescriptionId))
                .Select(item => item.PrescriptionId!)
                .ToListAsync();
            return referencedIds.ToHashSet();
        }

        public async Task<(bool Success, string? Error)> UpdateAsync(
            string visitId,
            MedicalVisit updatedRecord,
            IReadOnlyCollection<Prescription> prescriptions)
        {
            var record = await _context.MedicalVisits
                .Include(visit => visit.Prescriptions)
                .FirstOrDefaultAsync(visit =>
                    visit.VisitId == visitId &&
                    !visit.IsDeleted);

            if (record == null)
            {
                return (false, "Medical visit record not found.");
            }

            var existingById = record.Prescriptions.ToDictionary(prescription => prescription.PrescriptionId);
            var submittedIds = prescriptions
                .Where(prescription => !string.IsNullOrWhiteSpace(prescription.PrescriptionId))
                .Select(prescription => prescription.PrescriptionId)
                .ToList();
            if (submittedIds.Distinct().Count() != submittedIds.Count ||
                submittedIds.Any(id => !existingById.ContainsKey(id)))
            {
                return (false, "One or more prescriptions do not belong to this visit.");
            }

            var removedIds = existingById.Keys.Except(submittedIds).ToList();
            if (removedIds.Count > 0 && await _context.InvoiceItems.AnyAsync(item =>
                    item.PrescriptionId != null && removedIds.Contains(item.PrescriptionId)))
            {
                return (false, "A prescribed medicine linked to an invoice cannot be removed.");
            }

            var requestedQuantities = prescriptions
                .GroupBy(prescription => prescription.DrugId)
                .ToDictionary(group => group.Key, group => group.Sum(prescription => prescription.Quantity));
            var existingQuantities = record.Prescriptions
                .GroupBy(prescription => prescription.DrugId)
                .ToDictionary(group => group.Key, group => group.Sum(prescription => prescription.Quantity));
            var drugIds = requestedQuantities.Keys.Union(existingQuantities.Keys).ToList();
            var existingDrugs = await _context.Drugs
                .Where(drug => drugIds.Contains(drug.DrugID))
                .Select(drug => drug.DrugID)
                .ToListAsync();
            if (requestedQuantities.Keys.Except(existingDrugs).Any())
            {
                return (false, "Select a valid medicine for every prescription.");
            }

            await using var transaction = await _context.Database.BeginTransactionAsync();
            foreach (var drugId in drugIds)
            {
                existingQuantities.TryGetValue(drugId, out var oldQuantity);
                requestedQuantities.TryGetValue(drugId, out var newQuantity);
                var stockChange = oldQuantity - newQuantity;
                if (stockChange == 0)
                {
                    continue;
                }

                var stockQuery = _context.Drugs.Where(drug => drug.DrugID == drugId);
                if (stockChange > 0)
                {
                    await stockQuery.ExecuteUpdateAsync(updates => updates
                        .SetProperty(drug => drug.StockQuantity, drug => drug.StockQuantity + stockChange));
                }
                else
                {
                    var updatedRows = await stockQuery
                        .Where(drug => drug.IsActive && drug.StockQuantity >= -stockChange)
                        .ExecuteUpdateAsync(updates => updates
                            .SetProperty(drug => drug.StockQuantity, drug => drug.StockQuantity + stockChange));
                    if (updatedRows != 1)
                    {
                        await transaction.RollbackAsync();
                        return (false, "One or more selected medicines are inactive or do not have enough stock.");
                    }
                }
            }

            record.Symptoms = updatedRecord.Symptoms;
            record.Diagnosis = updatedRecord.Diagnosis;
            record.Treatment = updatedRecord.Treatment;
            record.Notes = updatedRecord.Notes;
            record.FollowUpDate = updatedRecord.FollowUpDate;
            record.UpdatedAt = DateTime.UtcNow;

            foreach (var submitted in prescriptions)
            {
                if (string.IsNullOrWhiteSpace(submitted.PrescriptionId))
                {
                    record.Prescriptions.Add(new Prescription
                    {
                        VisitId = record.VisitId,
                        DrugId = submitted.DrugId,
                        Dosage = submitted.Dosage,
                        Frequency = submitted.Frequency,
                        DurationDays = submitted.DurationDays,
                        Quantity = submitted.Quantity,
                        Instructions = submitted.Instructions
                    });
                    continue;
                }

                var existing = existingById[submitted.PrescriptionId];
                existing.DrugId = submitted.DrugId;
                existing.Dosage = submitted.Dosage;
                existing.Frequency = submitted.Frequency;
                existing.DurationDays = submitted.DurationDays;
                existing.Quantity = submitted.Quantity;
                existing.Instructions = submitted.Instructions;
            }

            foreach (var removedId in removedIds)
            {
                _context.Prescriptions.Remove(existingById[removedId]);
            }

            await _context.SaveChangesAsync();
            var billingError = await SyncPrescriptionInvoiceAsync(record);
            if (billingError != null)
            {
                await transaction.RollbackAsync();
                return (false, billingError);
            }

            await _context.SaveChangesAsync();
            await transaction.CommitAsync();
            return (true, null);
        }

        private async Task<string?> SyncPrescriptionInvoiceAsync(MedicalVisit record)
        {
            var invoice = await _context.Invoices
                .Include(item => item.Items)
                .FirstOrDefaultAsync(item => item.VisitId == record.VisitId);
            if (invoice?.IsDeleted == true)
                return "The invoice for this visit is deleted and cannot be updated.";

            var drugIds = record.Prescriptions.Select(prescription => prescription.DrugId).Distinct().ToList();
            var drugs = await _context.Drugs
                .Where(drug => drugIds.Contains(drug.DrugID))
                .Select(drug => new { drug.DrugID, drug.DrugName, drug.UnitPrice })
                .ToDictionaryAsync(drug => drug.DrugID);
            if (drugIds.Any(drugId => !drugs.ContainsKey(drugId)))
                return "One or more prescribed medicines could not be found; the bill was not changed.";

            if (invoice == null)
            {
                var consultationFee = await _context.Doctors
                    .Where(doctor => doctor.DoctorId == record.DoctorId)
                    .Select(doctor => (decimal?)doctor.ConsultationFee)
                    .SingleOrDefaultAsync();
                if (!consultationFee.HasValue)
                    return "The doctor for this visit could not be found; the bill was not changed.";

                invoice = new Invoice
                {
                    InvoiceNo = "INV-" + record.VisitId,
                    VisitId = record.VisitId,
                    PatientId = record.PatientId,
                    Subtotal = consultationFee.Value,
                    TotalAmount = consultationFee.Value,
                    IssuedAt = DateTime.UtcNow,
                    Status = consultationFee.Value == 0 ? InvoiceStatus.Paid : InvoiceStatus.Unpaid,
                    Items = new List<InvoiceItem>
                    {
                        new()
                        {
                            ItemType = InvoiceItemType.Consultation,
                            Description = "Consultation fee",
                            Quantity = 1,
                            UnitPrice = consultationFee.Value
                        }
                    }
                };
                _context.Invoices.Add(invoice);
            }

            var consultationItem = invoice.Items.FirstOrDefault(item => item.ItemType == InvoiceItemType.Consultation);
            if (consultationItem == null)
            {
                var consultationFee = await _context.Doctors
                    .Where(doctor => doctor.DoctorId == record.DoctorId)
                    .Select(doctor => (decimal?)doctor.ConsultationFee)
                    .SingleOrDefaultAsync();
                if (!consultationFee.HasValue)
                    return "The doctor for this visit could not be found; the bill was not changed.";

                consultationItem = new InvoiceItem
                {
                    ItemType = InvoiceItemType.Consultation,
                    Description = "Consultation fee",
                    Quantity = 1,
                    UnitPrice = consultationFee.Value
                };
                invoice.Items.Add(consultationItem);
            }

            foreach (var prescription in record.Prescriptions)
            {
                var drug = drugs[prescription.DrugId];
                var item = invoice.Items.FirstOrDefault(invoiceItem =>
                    invoiceItem.PrescriptionId == prescription.PrescriptionId);
                if (item == null)
                {
                    invoice.Items.Add(new InvoiceItem
                    {
                        ItemType = InvoiceItemType.Drug,
                        PrescriptionId = prescription.PrescriptionId,
                        Description = drug.DrugName,
                        Quantity = prescription.Quantity,
                        UnitPrice = drug.UnitPrice
                    });
                }
                else
                {
                    item.ItemType = InvoiceItemType.Drug;
                    item.Description = drug.DrugName;
                    item.Quantity = prescription.Quantity;
                    item.UnitPrice = drug.UnitPrice;
                }
            }

            invoice.Subtotal = invoice.Items
                .Where(item => item.ItemType == InvoiceItemType.Consultation || item.ItemType == InvoiceItemType.Drug)
                .Sum(item => item.Quantity * item.UnitPrice);
            invoice.TotalAmount = invoice.Subtotal;

            var successfulPayments = await _context.Payments
                .Where(payment => payment.InvoiceId == invoice.InvoiceId &&
                                  payment.Status == PaymentStatus.Successful &&
                                  !payment.IsDeleted)
                .SumAsync(payment => (decimal?)payment.Amount) ?? 0;
            invoice.Status = successfulPayments >= invoice.TotalAmount
                ? InvoiceStatus.Paid
                : successfulPayments > 0
                    ? InvoiceStatus.PartiallyPaid
                    : InvoiceStatus.Unpaid;

            return null;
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

        public async Task<(bool Success, int DeletedCount)> DeleteManyAsync(IReadOnlyCollection<string> visitIds)
        {
            var ids = visitIds.Distinct(StringComparer.Ordinal).ToList();
            if (ids.Count == 0)
            {
                return (false, 0);
            }

            var records = await _context.MedicalVisits
                .Where(visit => ids.Contains(visit.VisitId) && !visit.IsDeleted)
                .ToListAsync();

            if (records.Count != ids.Count)
            {
                return (false, 0);
            }

            foreach (var record in records)
            {
                record.IsDeleted = true;
                record.UpdatedAt = DateTime.Now;
            }

            await _context.SaveChangesAsync();
            return (true, records.Count);
        }
    }
}
