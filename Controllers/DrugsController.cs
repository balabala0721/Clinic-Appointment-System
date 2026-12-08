
using ClinicSystem.Data;
using ClinicSystem.Models.Entities;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace ClinicSystem.Controllers;

public class DrugsController : Controller
{
    private readonly ClinicDbContext db;

    public DrugsController(ClinicDbContext context)
    {
        db = context;
    }

    // Display all drugs


    public async Task<IActionResult> Index(
        string? category,
        decimal? minPrice,
        decimal? maxPrice,
        string? medicalUses,
        string? stockAvailability,
        string? sortOrder,
        int page = 1)
    {
        const int pageSize = 10;
        var query = db.Drugs.AsQueryable();

        // Non-admin users can only view active drugs
        if (!User.IsInRole("Admin"))
        {
            query = query.Where(d => d.IsActive);
        }

        // Filter by category
        if (!string.IsNullOrEmpty(category) &&
            Enum.TryParse<DrugCategory>(category, out var selectedCategory))
        {
            query = query.Where(d => d.DrugCategory == selectedCategory);
        }

        // Filter by minimum price
        if (minPrice.HasValue)
        {
            query = query.Where(d => d.UnitPrice >= minPrice.Value);
        }

        // Filter by maximum price
        if (maxPrice.HasValue)
        {
            query = query.Where(d => d.UnitPrice <= maxPrice.Value);
        }

        // Filter by medical uses
        if (!string.IsNullOrWhiteSpace(medicalUses))
        {
            query = query.Where(d =>
                d.MedicalUses.Contains(medicalUses));
        }

        // Filter stock before counting and paging so totals reflect all matching drugs.
        if (stockAvailability == "InStock")
        {
            query = query.Where(d => d.StockQuantity >= d.MinStockLevel && d.StockQuantity > 0);
        }
        else if (stockAvailability == "LowStock")
        {
            query = query.Where(d => d.StockQuantity > 0 && d.StockQuantity < d.MinStockLevel);
        }
        else if (stockAvailability == "OutOfStock")
        {
            query = query.Where(d => d.StockQuantity == 0);
        }

        // Sorting

        switch (sortOrder)
        {
            case "name_asc":
                query = query.OrderBy(d => d.DrugName);
                break;

            case "name_desc":
                query = query.OrderByDescending(d => d.DrugName);
                break;

            case "category_asc":
                query = query.OrderBy(d => d.DrugCategory);
                break;

            case "category_desc":
                query = query.OrderByDescending(d => d.DrugCategory);
                break;

            case "price_asc":
                query = query.OrderBy(d => d.UnitPrice);
                break;

            case "price_desc":
                query = query.OrderByDescending(d => d.UnitPrice);
                break;

            case "stock_asc":
                query = query.OrderBy(d => d.StockQuantity);
                break;

            case "stock_desc":
                query = query.OrderByDescending(d => d.StockQuantity);
                break;


            case "id_asc":
                query = query.OrderBy(d => d.DrugID);
                break;

            case "id_desc":
                query = query.OrderByDescending(d => d.DrugID);
                break;

            case "status_asc":
                query = query.OrderBy(d => d.StockQuantity == 0 ? 2 :
                                           d.StockQuantity < d.MinStockLevel ? 1 : 0);
                break;

            case "status_desc":
                query = query.OrderByDescending(d => d.StockQuantity == 0 ? 2 :
                                                    d.StockQuantity < d.MinStockLevel ? 1 : 0);
                break;

            case "availability_asc":
                query = query.OrderBy(d => d.IsActive);
                break;

            case "availability_desc":
                query = query.OrderByDescending(d => d.IsActive);
                break;


            default:
                query = query.OrderBy(d => d.DrugID);
                break;
        }


        var totalCount = await query.CountAsync();
        var totalPages = (int)Math.Ceiling(totalCount / (double)pageSize);
        page = totalPages == 0 ? 1 : Math.Clamp(page, 1, totalPages);
        var drugs = await query
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .ToListAsync();

        ViewBag.Page = page;
        ViewBag.PageSize = pageSize;
        ViewBag.TotalPages = totalPages;
        ViewBag.TotalCount = totalCount;
        ViewBag.LowStockCount = await db.Drugs.CountAsync(d => d.IsActive && d.StockQuantity < d.MinStockLevel);
        ViewBag.DrugCategories = new SelectList(
            Enum.GetValues<DrugCategory>(), category);

        ViewBag.MinPrice = minPrice;
        ViewBag.MaxPrice = maxPrice;
        ViewBag.MedicalUses = medicalUses;
        ViewBag.StockAvailability = stockAvailability;
        ViewBag.SortOrder = sortOrder;

        return View(drugs);
    }



    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> LowStock()
    {
        var lowStockDrugs = await db.Drugs
            .Where(d => d.IsActive &&
                        d.StockQuantity < d.MinStockLevel)
            .OrderBy(d => d.StockQuantity)
            .ToListAsync();

        return View(lowStockDrugs);
    }


    // Display drug details
    public async Task<IActionResult> Details(string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var drug = await db.Drugs
            .FirstOrDefaultAsync(d => d.DrugID == id);

        if (drug == null)
            return NotFound();

        return View(drug);
    }


    // GET: Drugs/Create
    [Authorize(Roles = "Admin")]
    public IActionResult Create()
    {
        ViewBag.DrugCategories = new SelectList(
            Enum.GetValues<DrugCategory>()
        );

        return View();
    }

    // POST: Drugs/Create
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Create(Drug drug)
    {
        if (ModelState.IsValid)
        {
            // Generate Drug ID automatically
            var drugIds = await db.Drugs.Select(d => d.DrugID).ToListAsync();
            var nextNumber = drugIds
                .Select(id => long.TryParse(id.AsSpan(3), out var number) ? number : 0L)
                .DefaultIfEmpty(0L)
                .Max() + 1;

            drug.DrugID = $"DRG{nextNumber:D5}";
            drug.AddedDate = DateTime.UtcNow;

            db.Drugs.Add(drug);

            await db.SaveChangesAsync();

            TempData["SuccessMessage"] = "Drug added successfully!";

            return RedirectToAction(nameof(Index));
        }

        // Reload category dropdown if validation fails
        ViewBag.DrugCategories = new SelectList(
            Enum.GetValues<DrugCategory>()
        );

        return View(drug);
    }


    // GET: Drugs/Edit/DRG00001
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var drug = await db.Drugs
            .FirstOrDefaultAsync(d => d.DrugID == id);

        if (drug == null)
            return NotFound();

        ViewBag.DrugCategories = new SelectList(
            Enum.GetValues<DrugCategory>(),
            drug.DrugCategory
        );

        return View(drug);
    }

    // POST: Drugs/Edit/DRG00001
    [HttpPost]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Edit(string id, Drug drug)
    {
        if (id != drug.DrugID)
            return NotFound();

        if (!ModelState.IsValid)
        {
            ViewBag.DrugCategories = new SelectList(
                Enum.GetValues<DrugCategory>(),
                drug.DrugCategory
            );

            return View(drug);
        }

        var existingDrug = await db.Drugs
            .FirstOrDefaultAsync(d => d.DrugID == id);

        if (existingDrug == null)
            return NotFound();

        // Update editable fields only
        existingDrug.DrugName = drug.DrugName;
        existingDrug.DrugCategory = drug.DrugCategory;
        existingDrug.Description = drug.Description;
        existingDrug.MedicalUses = drug.MedicalUses;
        existingDrug.UnitPrice = drug.UnitPrice;
        existingDrug.StockQuantity = drug.StockQuantity;
        existingDrug.MinStockLevel = drug.MinStockLevel;

        await db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Drug updated successfully!";

        return RedirectToAction(nameof(Index));
    }


    // GET: Drugs/Deactivate/DRG00001
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Deactivate(string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var drug = await db.Drugs
            .FirstOrDefaultAsync(d => d.DrugID == id);

        if (drug == null)
            return NotFound();

        return View(drug);
    }

    // POST: Drugs/Deactivate/DRG00001
    [HttpPost, ActionName("Deactivate")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeactivateConfirmed(string id)
    {
        var drug = await db.Drugs
            .FirstOrDefaultAsync(d => d.DrugID == id);

        if (drug == null)
            return NotFound();

        drug.IsActive = false;

        await db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Drug deactivated successfully!";

        return RedirectToAction(nameof(Index));
    }


    // GET: Drugs/Activate/DRG00001
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Activate(string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var drug = await db.Drugs
            .FirstOrDefaultAsync(d => d.DrugID == id);

        if (drug == null)
            return NotFound();

        return View(drug);
    }

    // POST: Drugs/Activate/DRG00001
    [HttpPost, ActionName("Activate")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> ActivateConfirmed(string id)
    {
        var drug = await db.Drugs
            .FirstOrDefaultAsync(d => d.DrugID == id);

        if (drug == null)
            return NotFound();

        drug.IsActive = true;

        await db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Drug activated successfully!";

        return RedirectToAction(nameof(Index));
    }

    // GET: Drugs/Delete/DRG00001
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> Delete(string id)
    {
        if (string.IsNullOrEmpty(id))
            return NotFound();

        var drug = await db.Drugs
            .FirstOrDefaultAsync(d => d.DrugID == id);

        if (drug == null)
            return NotFound();

        return View(drug);
    }

    // POST: Drugs/Delete/DRG00001
    [HttpPost, ActionName("Delete")]
    [ValidateAntiForgeryToken]
    [Authorize(Roles = "Admin")]
    public async Task<IActionResult> DeleteConfirmed(string id)
    {
        var drug = await db.Drugs
            .Include(d => d.Prescriptions)
            .FirstOrDefaultAsync(d => d.DrugID == id);

        if (drug == null)
            return NotFound();

        // Prevent deleting drugs that have prescription records
        if (drug.Prescriptions.Any())
        {
            TempData["ErrorMessage"] =
                "This drug cannot be deleted because it has prescription records. Please deactivate it instead.";

            return RedirectToAction(nameof(Index));
        }

        db.Drugs.Remove(drug);

        await db.SaveChangesAsync();

        TempData["SuccessMessage"] = "Drug deleted successfully!";

        return RedirectToAction(nameof(Index));
    }


}
