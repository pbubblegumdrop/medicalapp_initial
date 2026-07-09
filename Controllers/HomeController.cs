using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using medicalapp.Data;
using System.Linq;
using System.Threading.Tasks;

namespace medicalapp.Controllers
{
    public class HomeController : Controller
    {
        private readonly ApplicationDbContext _context;

        public HomeController(ApplicationDbContext context)
        {
            _context = context;
        }

        public IActionResult Index()
        {
            if (User.Identity?.IsAuthenticated == true)
            {
                if (User.IsInRole("Admin"))
                {
                    return RedirectToAction("Dashboard", "Admin");
                }
                if (User.IsInRole("Doctor"))
                {
                    return RedirectToAction("Dashboard", "Doctor");
                }
                if (User.IsInRole("Receptionist"))
                {
                    return RedirectToAction("Dashboard", "Receptionist");
                }
                if (User.IsInRole("Patient"))
                {
                    return RedirectToAction("Dashboard", "Patient");
                }
            }
            return View();
        }

        public async Task<IActionResult> Doctors(string searchTerm = null, string specialty = null)
        {
            var query = _context.Doctors
                .Include(d => d.User)
                .AsQueryable();

            if (!string.IsNullOrEmpty(searchTerm))
            {
                query = query.Where(d => 
                    d.User.FirstName.Contains(searchTerm) || 
                    d.User.LastName.Contains(searchTerm) ||
                    d.Specialization.Contains(searchTerm));
            }

            if (!string.IsNullOrEmpty(specialty) && specialty != "All")
            {
                query = query.Where(d => d.Specialization == specialty);
            }

            var doctors = await query.ToListAsync();

            ViewBag.Specialties = await _context.Doctors
                .Select(d => d.Specialization)
                .Distinct()
                .Where(s => s != null)
                .ToListAsync();

            ViewBag.SelectedSpecialty = specialty ?? "All";
            ViewBag.SearchTerm = searchTerm;

            return View(doctors);
        }

        public IActionResult Services()
        {
            return View();
        }

        public IActionResult Packages()
        {
            return View();
        }

        public IActionResult Contact()
        {
            return View();
        }
    }
}