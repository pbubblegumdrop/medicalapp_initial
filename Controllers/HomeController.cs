using System.Diagnostics;
using MedicalApp.Models;
using Microsoft.AspNetCore.Mvc;
using medicalapp.Services;

namespace medicalapp.Controllers
{
    public class HomeController : Controller
    {
        private readonly IUserService _userService;

        public HomeController(IUserService userService)
        {
            _userService = userService;
        }

        public IActionResult Index()
        {
            var route = RoleDashboardRoutes.FromPrincipal(User);
            if (route != null)
            {
                return RedirectToAction(route.Value.Action, route.Value.Controller);
            }

            return View();
        }

        public async Task<IActionResult> Doctors(string searchTerm = null, string specialty = null)
        {
            var result = await _userService.SearchPublicDoctorsAsync(searchTerm, specialty);

            ViewBag.Specialties = result.Specialties;
            ViewBag.SelectedSpecialty = result.SelectedSpecialty;
            ViewBag.SearchTerm = result.SearchTerm;

            return View(result.Doctors);
        }

        public IActionResult Services() => View();

        public IActionResult Packages() => View();

        public IActionResult Contact() => View();

        [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
        public IActionResult Error()
        {
            return View(new ErrorViewModel
            {
                RequestId = Activity.Current?.Id ?? HttpContext.TraceIdentifier
            });
        }
    }
}
