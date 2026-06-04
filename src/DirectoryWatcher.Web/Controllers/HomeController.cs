using System.Diagnostics;
using DirectoryWatcher.Web.Models;
using DirectoryWatcher.Web.Services;
using Microsoft.AspNetCore.Mvc;

namespace DirectoryWatcher.Web.Controllers;

public sealed class HomeController(IDirectoryScanner scanner) : Controller
{
    [HttpGet]
    public IActionResult Index()
    {
        return View(new ScanResult());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Index(string? path, CancellationToken cancellationToken)
    {
        var result = await scanner.ScanAsync(path ?? string.Empty, cancellationToken);
        return View(result);
    }

    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public IActionResult Error()
    {
        return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
    }
}
