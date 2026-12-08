using System.Security.Claims;
using ClinicSystem.Models.Entities;

namespace ClinicSystem.Helpers;

/// <summary>
/// The sidebar menu for each role, in one place. Views/Shared/_Nav.cshtml renders it.
/// To add a page to a menu: add a NavItem to that role's list below.
///   ActiveFor = the actions of that controller that should highlight the item
///   (null = every action of the controller, e.g. all Drugs pages).
/// Icons are Bootstrap Icons names (https://icons.getbootstrap.com).
///   Group = small heading shown above the first item of each group (null = no heading).
/// </summary>
public static class AppNav
{
    public record NavItem(string Label, string Icon, string Controller, string Action,
                          string[]? ActiveFor = null, string? CountKey = null, string? Group = null);

    public static string RoleOf(ClaimsPrincipal user) =>
        user.IsInRole(Roles.Admin) ? Roles.Admin
        : user.IsInRole(Roles.Doctor) ? Roles.Doctor
        : user.IsInRole(Roles.Patient) ? Roles.Patient
        : "";

    /// <summary>Each role's dashboard - the landing page after login and the "home" link.</summary>
    public static (string Controller, string Action) Home(ClaimsPrincipal user) =>
        RoleOf(user) == "" ? ("Account", "Login") : ("Dashboard", "Index");

    public static IReadOnlyList<NavItem> For(ClaimsPrincipal user) => RoleOf(user) switch
    {
        Roles.Patient => new NavItem[]
        {
            new("Home", "bi-house", "Dashboard", "Index"),
            new("Book appointment", "bi-calendar-plus", "Appointments", "Book", new[] { "Book" }),
            new("My appointments", "bi-calendar-check", "Appointments", "My", new[] { "My" }),
            new("Find the right doctor", "bi-search", "DoctorRecommendation", "Index"),
            new("Our Doctors", "bi-people", "OurDoctors", "Index"),
            new("Medical records", "bi-journal-medical", "MedicalVisit", "MyRecords", new[] { "MyRecords", "Details" }),
            new("My reports", "bi-file-earmark-text", "Reports", "Index"),
            new("Bills & payments", "bi-receipt", "Payment", "MyInvoices", new[] { "MyInvoices", "Checkout", "MyPayments", "PaymentDetails", "RequestCancellation" }),
            new("My profile", "bi-person", "Profile", "Index"),
        },
        Roles.Doctor => new NavItem[]
        {
            new("Today", "bi-house", "Dashboard", "Index"),
            new("Appointments", "bi-list-check", "Appointments", "Doctor", new[] { "Doctor" }),
            new("Our Doctors", "bi-people", "OurDoctors", "Index"),
            new("Schedule & leave", "bi-calendar-week", "DoctorSchedules", "Mine", new[] { "Mine" }),
            new("Medical records", "bi-journal-medical", "MedicalVisit", "MyRecords", new[] { "MyRecords", "Details" }),
            new("Drugs", "bi-capsule", "Drugs", "Index"),
            new("Reports", "bi-file-earmark-text", "Reports", "Index"),
            new("My profile", "bi-person", "Profile", "Index"),
        },
        Roles.Admin => new NavItem[]
        {
            new("Overview", "bi-speedometer2", "Dashboard", "Index"),
            new("Appointments", "bi-list-check", "Appointments", "Manage", new[] { "Manage" }, Group: "Daily work"),
            new("Payments", "bi-cash-coin", "Payment", "Index", new[] { "Index", "RecordPayment", "UpdatePayment" }, Group: "Daily work"),
            new("Cancellation requests", "bi-x-circle", "Payment", "CancellationRequests", new[] { "CancellationRequests", "ReviewCancellation" }, Group: "Daily work"),
            new("Doctor schedules", "bi-calendar-week", "DoctorSchedules", "Index", new[] { "Index", "Edit", "Doctor" }, Group: "Daily work"),
            new("Leave requests", "bi-airplane", "DoctorSchedules", "Leaves", new[] { "Leaves" }, CountKey: "pendingLeave", Group: "Daily work"),
            new("Conflicts", "bi-exclamation-triangle", "DoctorSchedules", "Conflicts", new[] { "Conflicts" }, Group: "Daily work"),
            new("Medical records", "bi-journal-medical", "MedicalVisit", "Index", Group: "Records"),
            new("Drugs", "bi-capsule", "Drugs", "Index", Group: "Records"),
            new("Reports", "bi-file-earmark-text", "Reports", "Index", Group: "Records"),
            new("Payment summary", "bi-graph-up", "Payment", "Summary", new[] { "Summary" }, Group: "Records"),
            new("Users Accounts", "bi-people", "UsersManagement", "Index", Group: "Administration"),
        },
        _ => Array.Empty<NavItem>()
    };

    public static bool IsActive(NavItem item, string? controller, string? action) =>
        string.Equals(item.Controller, controller, StringComparison.OrdinalIgnoreCase)
        && (item.ActiveFor == null || item.ActiveFor.Contains(action ?? "", StringComparer.OrdinalIgnoreCase));

    /// <summary>"Patient", "Doctor", "Administrator" - shown under the user's name.</summary>
    public static string RoleLabel(string role) => role switch
    {
        Roles.Admin => "Administrator",
        _ => role
    };
}
