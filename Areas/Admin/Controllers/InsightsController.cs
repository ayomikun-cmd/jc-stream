using CovenantMedia.Models;
using CovenantMedia.Services;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace CovenantMedia.Areas.Admin.Controllers;

[Area("Admin"), Authorize]
public sealed class InsightsController(TrafficLog traffic) : Controller
{
    public IActionResult Index(int days = 30)
    {
        days = days is 7 or 30 or 90 ? days : 30;
        ViewData["Title"] = "Site insights";
        ViewBag.Days = days;
        return View(traffic.Summarize(days));
    }
}
