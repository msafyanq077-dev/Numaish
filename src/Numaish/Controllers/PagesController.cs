using Microsoft.AspNetCore.Mvc;

namespace Numaish.Controllers;

public sealed class PagesController : Controller
{
    [HttpGet("/about")]
    public IActionResult About() => View();

    [HttpGet("/terms")]
    public IActionResult Terms() => View();

    [HttpGet("/privacy")]
    public IActionResult Privacy() => View();
}
