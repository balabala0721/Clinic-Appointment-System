using System.Security.Claims;
using ClinicSystem.Data;
using ClinicSystem.Models.ViewModels.AccVM;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicSystem.Controllers.Account
{
    // "My profile" for every role. Always the signed-in user's own record
    // (the ID comes from the login cookie, never from the URL).
    [Authorize]
    public class ProfileController(ClinicDbContext context) : Controller
    {
        public async Task<IActionResult> Index()
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            var user = await context.Users.AsNoTracking().FirstOrDefaultAsync(u => u.UserId == userId);

            if (user == null)
            {
                return NotFound();
            }

            var vm = new ProfileVM
            {
                User = user,
                Patient = await context.Patients.AsNoTracking().FirstOrDefaultAsync(p => p.UserId == user.UserId),
                Doctor = await context.Doctors.AsNoTracking().Include(d => d.Specialisation)
                                              .FirstOrDefaultAsync(d => d.UserId == user.UserId)
            };

            return View(vm);
        }
    }
}
