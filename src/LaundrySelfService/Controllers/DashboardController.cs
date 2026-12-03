using LaundrySelfService.Models;
using LaundrySelfService.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace LaundrySelfService.Controllers;

[Authorize]
public class DashboardController(DashboardService dashboard, MachineService machines) : Controller
{
    [HttpGet]
    public async Task<IActionResult> Index(CancellationToken ct)
    {
        ViewData["Title"] = "Dashboard";
        return View(await dashboard.GetAsync(ct));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Finish(int id, CancellationToken ct)
    {
        try
        {
            await machines.FinishAsync(id, ct);
            TempData["Success"] = "Transaksi ditandai selesai dan mesin kembali tersedia.";
        }
        catch (BusinessRuleException ex)
        {
            TempData["Error"] = ex.Message;
        }

        return RedirectToAction(nameof(Index));
    }
}
