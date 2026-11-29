using ClinicSystem.Data;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using ClinicSystem.Models.ViewModels.AdminVM;

namespace ClinicSystem.Controllers.Admin
{
    [Authorize(Roles = "Admin")]
    public class UsersManagementController(ClinicDbContext context) : Controller
    {
        public async Task<IActionResult> Index()
        {
            var users = await context.Users.ToListAsync();

            return View(users);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(string id)
        {
            var user = await context.Users.FindAsync(id);

            return View(user);
        }

        [HttpGet]
        public IActionResult Add()
        {
            return View();
        }

        [HttpPost]
        public async Task<IActionResult> Add(AccAddVM vm)
        {
            return View(vm);
        }
    }
}
