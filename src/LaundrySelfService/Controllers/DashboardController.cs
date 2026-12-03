using Microsoft.AspNetCore.Mvc;

namespace LaundrySelfService.Controllers;

public class DashboardController : Controller
{
    public IActionResult Index()
    {
        ViewData["Title"] = "Dashboard";
        return View();
    }
}
