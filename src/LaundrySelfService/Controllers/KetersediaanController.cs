using LaundrySelfService.Models;
using LaundrySelfService.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;

namespace LaundrySelfService.Controllers;

[AllowAnonymous]
[EnableRateLimiting("public-read")]
public class KetersediaanController(AvailabilityService availability) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(MachineType? type, CancellationToken ct)
    {
        ViewData["Title"] = "Ketersediaan Mesin";
        return View(await availability.GetAsync(type, ct));
    }
}
