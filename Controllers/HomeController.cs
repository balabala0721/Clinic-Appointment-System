using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicSystem.Controllers
{
    public class HomeController : Controller
    {
        // "Home" is each role's dashboard (Patient / Doctor / Admin) - see DashboardController.
        [Authorize]
        public IActionResult Index()
        {
            return RedirectToAction("Index", "Dashboard");
        }
    }
}
