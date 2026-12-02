using ClinicSystem.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicSystem.Controllers
{
    public class HomeController : Controller
    {
        // Landing page after login: each role sees its own dashboard (Views/Home/<Role>.cshtml).
        [Authorize]
        public IActionResult Index()
        {
            if (User.IsInRole(Roles.Admin)) return View("Admin");
            if (User.IsInRole(Roles.Doctor)) return View("Doctor");
            if (User.IsInRole(Roles.Patient)) return View("Patient");
            return View("~/Views/Home/MainMenu.cshtml");
        }
    }
}
