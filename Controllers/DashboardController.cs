using ClinicSystem.Models.Entities;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ClinicSystem.Controllers;

/// <summary>
/// Role dashboards (UI redesign): Views/Dashboard/Admin, Doctor, Patient.
/// The views load their own read-only data through injected services.
/// </summary>
[Authorize]
public class DashboardController : Controller
{
    public IActionResult Index()
    {
        if (User.IsInRole(Roles.Admin)) return View("Admin");
        if (User.IsInRole(Roles.Doctor)) return View("Doctor");
        if (User.IsInRole(Roles.Patient)) return View("Patient");
        return Forbid();
    }
}
