using DishFinder.Models;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;
using DishFinder.Extensions;

namespace DishFinder.Controllers
{
    public class HomeController : Controller
    {
        public IActionResult Stalls()
        {
            return View();
        }
        public IActionResult Index()
        {
            // Redirect any direct /Home or /Home/Index links safely to Discovery (Stalls/Index)
            return RedirectToAction("Index", "Stalls");
        }

        public IActionResult Privacy()
        {
            return View();
        }

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel { RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier });
        }
    }
}
