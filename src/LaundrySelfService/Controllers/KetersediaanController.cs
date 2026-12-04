using LaundrySelfService.Models;
using LaundrySelfService.Services;
using LaundrySelfService.ViewModels;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LaundrySelfService.Controllers;

[AllowAnonymous]
public class KetersediaanController(AvailabilityService availability, IClock clock) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Ketersediaan Mesin";
        ViewBag.UpdatedAt = clock.Now;
        return View(await availability.GetAsync(null, ct));
    }
}
