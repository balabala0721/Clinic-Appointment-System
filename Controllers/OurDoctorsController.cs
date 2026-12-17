using ClinicSystem.Data;
using ClinicSystem.Models.Account;
using ClinicSystem.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicSystem.Controllers
{
    public class OurDoctorsController(ClinicDbContext db) : Controller
    {
        public async Task<IActionResult> Index()
        {
            var doctors = await db.Doctors.Include(doctor => doctor.User).Include(doctor => doctor.Specialisation).Where(doctor => doctor.User.AccountStatus == AccountStatus.Active)
                .OrderBy(doctor => doctor.User.FullName).AsNoTracking().ToListAsync();

            return View(doctors);
        }
    }
}
