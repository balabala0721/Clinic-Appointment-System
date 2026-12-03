using ClinicSystem.Config;
using ClinicSystem.Models.Entities;
using ClinicSystem.Models.Account;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ClinicSystem.Data;

/// <summary>
/// Seeds an empty development database with the clinic data currently used by the app.
/// Runs only in Development (see Program.cs); populated databases are left unchanged.
/// </summary>
public static class DevDataSeeder
{
    // Marks development accounts. The temporary login page doesn't check passwords.
    public const string DemoPasswordHash = "DEV-ONLY-NO-PASSWORD";

    // Password for every demo account in development (meets the app's password rules).
    public const string DemoPassword = "Clinic@123";

    /// <summary>
    /// Gives demo accounts that still hold the placeholder a real hash of <see cref="DemoPassword"/>,
    /// so they can log in on the normal login page. Also fixes databases seeded earlier.
    /// </summary>
    public static async Task SetDemoPasswordsAsync(ClinicDbContext db)
    {
        var users = await db.Users.Where(u => u.PasswordHash == DemoPasswordHash).ToListAsync();
        if (users.Count == 0) return;
        var hasher = new PasswordHasher<User>();
        foreach (var user in users)
            user.PasswordHash = hasher.HashPassword(user, DemoPassword);
        await db.SaveChangesAsync();
    }

    public static async Task SeedAsync(ClinicDbContext db)
    {
        if (await db.Users.AnyAsync())
            return;

        // ---------------------------------------------------------- specialisations
        var gp = new Specialisation { SpecialisationId = "SPC0001", Name = ClinicSettings.FallbackSpecialisation };
        var paeds = new Specialisation { SpecialisationId = "SPC0002", Name = "Paediatrics" };
        var derm = new Specialisation { SpecialisationId = "SPC0003", Name = "Dermatology" };
        db.Specialisations.AddRange(gp, paeds, derm);

        // ------------------------------------------------------------------ users
        User NewUser(string id, string email, string role, string fullName, string? phoneNo = null) => new()
        {
            UserId = id,
            FullName = fullName,
            PhoneNo = phoneNo,
            Email = email,
            PasswordHash = DemoPasswordHash,
            Role = Enum.Parse<Role>(role),
            CreatedAt = DateTime.UtcNow
        };

        var uChan = NewUser("USR00001", "chanjh-pm25@student.tarc.edu.my", Roles.Patient.ToString(), "Chan Jing Hui");
        var admin = NewUser("USR0002", "admin@clinic.test", Roles.Admin.ToString(), "Clinic Admin");
        var uTan = NewUser("USR0003", "dr.tan@clinic.test", Roles.Doctor.ToString(), "Dr Tan Wei Ming");
        var uLim = NewUser("USR0004", "dr.lim@clinic.test", Roles.Doctor.ToString(), "Dr Lim Mei Ling");
        var uRaj = NewUser("USR0005", "dr.rajesh@clinic.test", Roles.Doctor.ToString(), "Dr Rajesh Kumar");
        var uAis = NewUser("USR0006", "dr.aisyah@clinic.test", Roles.Doctor.ToString(), "Dr Nur Aisyah");
        var uAli = NewUser("USR0007", "ali@clinic.test", Roles.Patient.ToString(), "Ali bin Ahmad", "012-345 6789");
        var uMei = NewUser("USR0008", "meiling@clinic.test", Roles.Patient.ToString(), "Wong Mei Ling", "013-222 3344");
        var uSiva = NewUser("USR0009", "siva@clinic.test", Roles.Patient.ToString(), "Siva Raman", "014-555 6677");
        db.Users.AddRange(uChan, admin, uTan, uLim, uRaj, uAis, uAli, uMei, uSiva);
        await db.SaveChangesAsync();

        // ---------------------------------------------------------------- doctors
        var tan = new Doctor
        {
            DoctorId = "DOC0001",
            UserId = uTan.UserId,
            SpecialisationId = gp.SpecialisationId,
            User = uTan,
            Qualifications = "MBBS,MRCP",
            YearsOfExperience = 12,
            ConsultationFee = 40,
            Bio = "Experienced general practitioner focused on preventive care and chronic disease management.",
            Specialisation = gp
        };
        var lim = new Doctor
        {
            DoctorId = "DOC0002",
            UserId = uLim.UserId,
            SpecialisationId = gp.SpecialisationId,
            User = uLim,
            Qualifications = "MBBS,MMed (Family Medicine)",
            YearsOfExperience = 9,
            ConsultationFee = 40,
            Bio = "Family medicine doctor providing care for adults and common acute conditions.",
            Specialisation = gp
        };
        var raj = new Doctor
        {
            DoctorId = "DOC0003",
            UserId = uRaj.UserId,
            SpecialisationId = paeds.SpecialisationId,
            User = uRaj,
            Qualifications = "MBBS,MMed (Paediatrics)",
            YearsOfExperience = 15,
            ConsultationFee = 60,
            Bio = "Paediatrician specialising in childhood vaccinations and developmental health.",
            Specialisation = paeds
        };
        var ais = new Doctor
        {
            DoctorId = "DOC0004",
            UserId = uAis.UserId,
            SpecialisationId = derm.SpecialisationId,
            User = uAis,
            Qualifications = "MBBS,MMed (Dermatology)",
            YearsOfExperience = 11,
            ConsultationFee = 80,
            Bio = "Dermatologist treating skin, hair and nail conditions for patients of all ages.",
            Specialisation = derm
        };
        db.Doctors.AddRange(tan, lim, raj, ais);

        // --------------------------------------------------------------- patients
        var ali = new Patient
        {
            PatientId = "PAT00001",
            UserId = uAli.UserId,
            User = uAli,
            IdType = IdType.NRIC,
            IdNumber = "900101-10-1234",
            Gender = Gender.Male,
            DateOfBirth = new DateOnly(1990, 1, 1),
            EmergencyContactName = "Ahmad bin Ali",
            EmergencyContactPhone = "012-111 2233",
            Nationality = Nationality.Malaysian,
            Address = "12 Jalan Melati, Kuala Lumpur"
        };
        var mei = new Patient
        {
            PatientId = "PAT00002",
            UserId = uMei.UserId,
            User = uMei,
            IdType = IdType.NRIC,
            IdNumber = "950505-14-5678",
            Gender = Gender.Female,
            DateOfBirth = new DateOnly(1995, 5, 5),
            EmergencyContactName = "Wong Kok Wai",
            EmergencyContactPhone = "013-444 5566",
            Nationality = Nationality.Malaysian,
            Address = "8 Jalan Mawar, Petaling Jaya"
        };
        var siva = new Patient
        {
            PatientId = "PAT00003",
            UserId = uSiva.UserId,
            User = uSiva,
            IdType = IdType.NRIC,
            IdNumber = "880808-08-9012",
            Gender = Gender.Male,
            DateOfBirth = new DateOnly(1988, 8, 8),
            EmergencyContactName = "Priya Raman",
            EmergencyContactPhone = "014-777 8899",
            Nationality = Nationality.Malaysian,
            Address = "25 Jalan Bukit, Subang Jaya"
        };
        db.Patients.AddRange(ali, mei, siva);
        await db.SaveChangesAsync();

        // ----------------------------------------------------------------- drugs
        var addedDate = DateTime.UtcNow.Date;

        void AddDrug(string id, string name, DrugCategory category, string description,
            string medicalUses, decimal unitPrice, int stockQuantity, int minStockLevel)
        {
            db.Drugs.Add(new Drug
            {
                DrugID = $"DRG{int.Parse(id.AsSpan(3)):D4}",
                DrugName = name,
                DrugCategory = category,
                Description = description,
                MedicalUses = medicalUses,
                UnitPrice = unitPrice,
                AddedDate = addedDate,
                StockQuantity = stockQuantity,
                MinStockLevel = minStockLevel,
                IsActive = true
            });
        }

        // Analgesics
        AddDrug("DRG00001", "Paracetamol 500mg", DrugCategory.Analgesics, "Pain relief tablet", "Fever and mild pain", 5.00m, 100, 20);
        AddDrug("DRG00002", "Ibuprofen 200mg", DrugCategory.Analgesics, "Anti-inflammatory tablet", "Pain and inflammation", 8.50m, 80, 20);
        AddDrug("DRG00003", "Diclofenac 50mg", DrugCategory.Analgesics, "Anti-inflammatory tablet", "Joint and muscle pain", 10.00m, 60, 15);

        // Antibiotics
        AddDrug("DRG00004", "Amoxicillin 250mg", DrugCategory.Antibiotics, "Antibiotic capsule", "Bacterial infections", 12.00m, 80, 20);
        AddDrug("DRG00005", "Azithromycin 250mg", DrugCategory.Antibiotics, "Antibiotic tablet", "Bacterial infections", 18.00m, 50, 10);
        AddDrug("DRG00006", "Cephalexin 500mg", DrugCategory.Antibiotics, "Antibiotic capsule", "Bacterial infections", 15.00m, 60, 15);

        // Antihistamines
        AddDrug("DRG00007", "Cetirizine 10mg", DrugCategory.Antihistamines, "Antihistamine tablet", "Allergy symptoms", 5.00m, 100, 20);
        AddDrug("DRG00008", "Loratadine 10mg", DrugCategory.Antihistamines, "Non-drowsy allergy tablet", "Allergic rhinitis", 6.00m, 80, 20);
        AddDrug("DRG00009", "Chlorpheniramine 4mg", DrugCategory.Antihistamines, "Antihistamine tablet", "Allergy and itching", 4.00m, 70, 15);

        // Antacids
        AddDrug("DRG00010", "Omeprazole 20mg", DrugCategory.Antacids, "Acid-reducing capsule", "Acid reflux", 9.50m, 60, 15);
        AddDrug("DRG00011", "Famotidine 20mg", DrugCategory.Antacids, "Acid-reducing tablet", "Stomach acid problems", 7.00m, 50, 10);
        AddDrug("DRG00012", "Aluminium Hydroxide", DrugCategory.Antacids, "Antacid suspension", "Heartburn", 8.00m, 40, 10);

        // Antidiabetics
        AddDrug("DRG00013", "Metformin 500mg", DrugCategory.Antidiabetics, "Oral diabetes tablet", "Type 2 diabetes", 6.00m, 100, 20);
        AddDrug("DRG00014", "Gliclazide 80mg", DrugCategory.Antidiabetics, "Oral diabetes tablet", "Type 2 diabetes", 12.00m, 50, 10);
        AddDrug("DRG00015", "Glimepiride 2mg", DrugCategory.Antidiabetics, "Oral diabetes tablet", "Type 2 diabetes", 10.00m, 50, 10);

        // Bronchodilators
        AddDrug("DRG00016", "Salbutamol 100mcg", DrugCategory.Bronchodilators, "Inhaler", "Asthma symptoms", 15.00m, 30, 10);
        AddDrug("DRG00017", "Theophylline 200mg", DrugCategory.Bronchodilators, "Bronchodilator tablet", "Airway conditions", 11.00m, 40, 10);
        AddDrug("DRG00018", "Ipratropium 20mcg", DrugCategory.Bronchodilators, "Inhaler", "Airway narrowing", 20.00m, 25, 5);

        // Vitamins
        AddDrug("DRG00019", "Vitamin C 500mg", DrugCategory.Vitamins, "Vitamin supplement", "Vitamin C supplementation", 5.00m, 100, 20);
        AddDrug("DRG00020", "Vitamin B Complex", DrugCategory.Vitamins, "Vitamin supplement", "Vitamin B supplementation", 8.00m, 80, 20);
        AddDrug("DRG00021", "Vitamin D3 1000IU", DrugCategory.Vitamins, "Vitamin supplement", "Vitamin D supplementation", 9.00m, 60, 15);

        // Corticosteroids
        AddDrug("DRG00022", "Prednisolone 5mg", DrugCategory.Corticosteroids, "Steroid tablet", "Inflammatory conditions", 7.00m, 50, 10);
        AddDrug("DRG00023", "Hydrocortisone 1%", DrugCategory.Corticosteroids, "Topical cream", "Skin inflammation", 12.00m, 40, 10);
        AddDrug("DRG00024", "Dexamethasone 0.5mg", DrugCategory.Corticosteroids, "Steroid tablet", "Inflammatory conditions", 8.00m, 40, 10);

        // Dermatologicals
        AddDrug("DRG00025", "Clotrimazole 1%", DrugCategory.Dermatologicals, "Antifungal cream", "Fungal skin infections", 9.00m, 50, 10);
        AddDrug("DRG00026", "Calamine Lotion", DrugCategory.Dermatologicals, "Skin lotion", "Itchy skin", 6.00m, 40, 10);
        AddDrug("DRG00027", "Mupirocin 2%", DrugCategory.Dermatologicals, "Topical antibiotic ointment", "Bacterial skin infections", 14.00m, 30, 10);

        // Cardiovascular
        AddDrug("DRG00028", "Amlodipine 5mg", DrugCategory.Cardiovascular, "Blood pressure tablet", "Hypertension", 8.00m, 80, 20);
        AddDrug("DRG00029", "Atenolol 50mg", DrugCategory.Cardiovascular, "Beta blocker tablet", "Hypertension", 7.00m, 60, 15);
        AddDrug("DRG00030", "Losartan 50mg", DrugCategory.Cardiovascular, "Blood pressure tablet", "Hypertension", 10.00m, 60, 15);

        // Gastrointestinal
        AddDrug("DRG00031", "Loperamide 2mg", DrugCategory.Gastrointestinal, "Anti-diarrhoeal capsule", "Diarrhoea", 5.00m, 50, 10);
        AddDrug("DRG00032", "Domperidone 10mg", DrugCategory.Gastrointestinal, "Antiemetic tablet", "Nausea and vomiting", 6.00m, 50, 10);
        AddDrug("DRG00033", "Lactulose Syrup", DrugCategory.Gastrointestinal, "Oral syrup", "Constipation", 12.00m, 30, 10);

        // Muscle relaxants
        AddDrug("DRG00034", "Baclofen 10mg", DrugCategory.MuscleRelaxants, "Muscle relaxant tablet", "Muscle spasm", 9.00m, 40, 10);
        AddDrug("DRG00035", "Tizanidine 2mg", DrugCategory.MuscleRelaxants, "Muscle relaxant tablet", "Muscle spasticity", 11.00m, 30, 10);
        AddDrug("DRG00036", "Orphenadrine 35mg", DrugCategory.MuscleRelaxants, "Muscle relaxant tablet", "Muscle pain and spasm", 8.00m, 40, 10);

        // Ophthalmic
        AddDrug("DRG00037", "Chloramphenicol Eye Drops", DrugCategory.Ophthalmic, "Eye drops", "Bacterial eye infections", 10.00m, 30, 10);
        AddDrug("DRG00038", "Artificial Tears", DrugCategory.Ophthalmic, "Lubricating eye drops", "Dry eyes", 8.00m, 40, 10);
        AddDrug("DRG00039", "Timolol 0.5%", DrugCategory.Ophthalmic, "Eye drops", "Glaucoma", 15.00m, 20, 5);

        // Ear, Nose and Throat
        AddDrug("DRG00040", "Sodium Chloride Nasal Spray", DrugCategory.ENT, "Nasal spray", "Nasal congestion", 8.00m, 40, 10);
        AddDrug("DRG00041", "Betahistine 16mg", DrugCategory.ENT, "Tablet", "Vertigo symptoms", 10.00m, 50, 10);
        AddDrug("DRG00042", "Carbamide Peroxide Ear Drops", DrugCategory.ENT, "Ear drops", "Ear wax removal", 9.00m, 30, 10);

        // Antiseptics
        AddDrug("DRG00043", "Povidone Iodine 10%", DrugCategory.Antiseptics, "Antiseptic solution", "Skin disinfection", 8.00m, 50, 10);
        AddDrug("DRG00044", "Chlorhexidine Solution", DrugCategory.Antiseptics, "Antiseptic solution", "Wound cleaning", 10.00m, 40, 10);
        AddDrug("DRG00045", "Hydrogen Peroxide 3%", DrugCategory.Antiseptics, "Antiseptic solution", "Antiseptic use", 6.00m, 30, 10);

        await db.SaveChangesAsync();

        // -------------------------------------------------------------- schedules
        var from = new DateOnly(2026, 9, 1);

        var scheduleSeedIndex = 0;
        void Weekly(Doctor d, byte day, int startH, int endH, int? breakH, int slotMin) =>
            db.DoctorSchedules.Add(new DoctorSchedule
            {
                ScheduleId = $"SCH{++scheduleSeedIndex:D4}",
                DoctorId = d.DoctorId,
                DayOfWeek = day,
                StartTime = new TimeOnly(startH, 0),
                EndTime = new TimeOnly(endH, 0),
                BreakStart = breakH.HasValue ? new TimeOnly(breakH.Value, 0) : null,
                BreakEnd = breakH.HasValue ? new TimeOnly(breakH.Value + 1, 0) : null,
                SlotDurationMinutes = slotMin,
                EffectiveFrom = from,
                IsActive = true
            });

        for (byte day = 1; day <= 5; day++)
            Weekly(tan, day, 9, 17, 13, 15);
        Weekly(tan, 6, 9, 12, null, 15);

        for (byte day = 1; day <= 5; day++)
            Weekly(lim, day, 14, 21, 18, 15);

        for (byte day = 1; day <= 5; day++)
            Weekly(raj, day, 9, 13, null, 20);

        Weekly(ais, 2, 10, 16, 12, 30);
        Weekly(ais, 4, 10, 16, 12, 30);
        await db.SaveChangesAsync();

        await AddSampleAppointmentsAsync(db);
    }

    /// <summary>
    /// Appointments + leave. Also used by "Reset demo data" on the login page.
    /// </summary>
    public static async Task AddSampleAppointmentsAsync(ClinicDbContext db)
    {
        var today = ClinicClock.Today;
        var patient = await db.Patients.SingleAsync(p => p.PatientId == "PAT00002");
        var doctor = await db.Doctors.SingleAsync(d => d.DoctorId == "DOC0004");
        var bookedBy = await db.Users.SingleAsync(u => u.UserId == "USR0007");
        var leaveDoctor = await db.Doctors.SingleAsync(d => d.DoctorId == "DOC0002");
        var admin = await db.Users.SingleAsync(u => u.UserId == "USR0002");

        db.Appointments.Add(new Appointment
        {
            AppointmentId = "APT00001",
            PatientId = patient.PatientId,
            DoctorId = doctor.DoctorId,
            AppointmentDate = today.AddDays(2),
            StartTime = new TimeOnly(11, 30),
            EndTime = new TimeOnly(12, 0),
            Status = AppointmentStatus.Confirmed,
            BookedByUserId = bookedBy.UserId,
            CreatedAt = DateTime.UtcNow
        });

        db.DoctorLeaves.Add(new DoctorLeave
        {
            LeaveId = "LEV00001",
            DoctorId = leaveDoctor.DoctorId,
            StartDate = today,
            EndDate = today,
            StartTime = new TimeOnly(0, 12),
            EndTime = new TimeOnly(23, 11),
            Status = LeaveStatus.Rejected,
            ReviewedByUserId = admin.UserId,
            CreatedAt = DateTime.UtcNow
        });

        await db.SaveChangesAsync();
    }

    /// <summary>Deletes all appointments and leave, then restores their sample rows. Users/doctors/schedules stay.</summary>
    public static async Task ResetAppointmentsAsync(ClinicDbContext db)
    {
        // Appointments point at each other (RescheduledFromId), so clear that link before deleting.
        var appts = await db.Appointments.ToListAsync();
        foreach (var a in appts) a.RescheduledFromId = null;
        await db.SaveChangesAsync();

        db.Appointments.RemoveRange(appts);
        db.DoctorLeaves.RemoveRange(await db.DoctorLeaves.ToListAsync());
        await db.SaveChangesAsync();

        await AddSampleAppointmentsAsync(db);
    }

}
