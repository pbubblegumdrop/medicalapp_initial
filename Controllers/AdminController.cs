using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using medicalapp.Data;
using medicalapp.Models;
using medicalapp.Models.ViewModels;

namespace medicalapp.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public AdminController(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        // GET: Admin Dashboard
        public async Task<IActionResult> Dashboard()
        {
            var viewModel = new AdminDashboardViewModel
            {
                TotalUsers = await _userManager.Users.CountAsync(),
                TotalPatients = await _context.Patients.CountAsync(),
                TotalDoctors = await _context.Doctors.CountAsync(),
                TotalAppointments = await _context.Appointments.CountAsync(),
                TodayAppointments = await _context.Appointments
                    .CountAsync(a => a.AppointmentDate.Date == DateTime.Today),
                PendingAppointments = await _context.Appointments
                    .CountAsync(a => a.Status == "Pending"),
                RecentUsers = await _userManager.Users
                    .OrderByDescending(u => u.CreatedAt)
                    .Take(5)
                    .ToListAsync(),
                RecentAppointments = await _context.Appointments
                    .Include(a => a.Patient)
                        .ThenInclude(p => p.User)
                    .Include(a => a.Doctor)
                        .ThenInclude(d => d.User)
                    .OrderByDescending(a => a.CreatedAt)
                    .Take(5)
                    .ToListAsync()
            };

            return View(viewModel);
        }

        // GET: User Management
        public async Task<IActionResult> Users(string searchTerm = null)
        {
            var query = _userManager.Users.AsQueryable();

            if (!string.IsNullOrEmpty(searchTerm))
            {
                query = query.Where(u =>
                    u.Email.Contains(searchTerm) ||
                    u.FirstName.Contains(searchTerm) ||
                    u.LastName.Contains(searchTerm));
            }

            var users = await query
                .OrderBy(u => u.FirstName)
                .ToListAsync();

            var userRoles = new Dictionary<string, List<string>>();
            foreach (var user in users)
            {
                var roles = await _userManager.GetRolesAsync(user);
                userRoles[user.Id] = roles.ToList();
            }

            ViewBag.UserRoles = userRoles;
            ViewBag.SearchTerm = searchTerm;

            return View(users);
        }

        // GET: User Details
        public async Task<IActionResult> UserDetails(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var user = await _userManager.FindByIdAsync(id);
            if (user == null)
            {
                return NotFound();
            }

            var roles = await _userManager.GetRolesAsync(user);
            var allRoles = await _roleManager.Roles.ToListAsync();

            var viewModel = new UserDetailsViewModel
            {
                User = user,
                CurrentRoles = roles.ToList(),
                AllRoles = allRoles.Select(r => r.Name).ToList()
            };

            return View(viewModel);
        }

        // POST: Update User Roles
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRoles(string userId, List<string> roles)
        {
            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
            {
                return NotFound();
            }

            var currentRoles = await _userManager.GetRolesAsync(user);
            await _userManager.RemoveFromRolesAsync(user, currentRoles);

            if (roles != null && roles.Any())
            {
                await _userManager.AddToRolesAsync(user, roles);
            }

            TempData["Success"] = "User roles updated successfully!";
            return RedirectToAction("UserDetails", new { id = userId });
        }

        // GET: Pending Doctors (Verification)


        // GET: Doctor Details for Admin
        public async Task<IActionResult> DoctorDetails(int id)
        {
            var doctor = await _context.Doctors
                .Include(d => d.User)
                .Include(d => d.Appointments)
                .FirstOrDefaultAsync(d => d.Id == id);

            if (doctor == null)
            {
                return NotFound();
            }

            return View(doctor);
        }

        // GET: System Settings
        public IActionResult Settings()
        {
            var settings = new SystemSettingsViewModel
            {
                ClinicName = "MediCloud Hospital",
                ClinicAddress = "123 Jalan Medik, 47100 Puchong",
                ClinicPhone = "03-1234 5678",
                ClinicEmail = "info@medicloud.com"
            };
            return View(settings);
        }

        // POST: Update Settings
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Settings(SystemSettingsViewModel model)
        {
            if (ModelState.IsValid)
            {
                TempData["Success"] = "Settings updated successfully!";
                return RedirectToAction("Settings");
            }
            return View(model);
        }

        private readonly string _departmentsFilePath = Path.Combine(Directory.GetCurrentDirectory(), "departments.json");

        private List<string> LoadDepartments()
        {
            if (!System.IO.File.Exists(_departmentsFilePath))
            {
                var defaultDepartments = new List<string>
                {
                    "Cardiology Department",
                    "Pediatrics Department",
                    "Orthopedics Department",
                    "Neurology Department",
                    "Dermatology Department",
                    "Ophthalmology Department",
                    "ENT Department",
                    "Psychiatry Department"
                };
                SaveDepartments(defaultDepartments);
                return defaultDepartments;
            }

            try
            {
                var json = System.IO.File.ReadAllText(_departmentsFilePath);
                return System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
            }
            catch
            {
                return new List<string>();
            }
        }

        private void SaveDepartments(List<string> departments)
        {
            try
            {
                var json = System.Text.Json.JsonSerializer.Serialize(departments, new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
                System.IO.File.WriteAllText(_departmentsFilePath, json);
            }
            catch
            {
                // Log or ignore
            }
        }

        // GET: Manage Departments
        public async Task<IActionResult> Departments()
        {
            var departments = LoadDepartments();
            return View(departments);
        }

        // POST: Add Department
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddDepartment(string departmentName)
        {
            if (!string.IsNullOrEmpty(departmentName))
            {
                var departments = LoadDepartments();
                if (!departments.Contains(departmentName, StringComparer.OrdinalIgnoreCase))
                {
                    departments.Add(departmentName);
                    SaveDepartments(departments);
                    TempData["Success"] = $"Department '{departmentName}' added successfully!";
                }
                else
                {
                    TempData["Error"] = $"Department '{departmentName}' already exists.";
                }
            }
            return RedirectToAction("Departments");
        }

        // POST: Delete Department
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDepartment(string departmentName)
        {
            if (!string.IsNullOrEmpty(departmentName))
            {
                var hasDoctors = await _context.Doctors.AnyAsync(d => d.Department == departmentName);
                if (hasDoctors)
                {
                    TempData["Error"] = $"Cannot delete '{departmentName}' - it has doctors assigned to it.";
                    return RedirectToAction("Departments");
                }

                var departments = LoadDepartments();
                if (departments.Contains(departmentName))
                {
                    departments.Remove(departmentName);
                    SaveDepartments(departments);
                    TempData["Success"] = $"Department '{departmentName}' deleted successfully!";
                }
            }
            return RedirectToAction("Departments");
        }

        // GET: Create User (Admin)
        public IActionResult CreateUser()
        {
            var viewModel = new AdminCreateUserViewModel();
            return View(viewModel);
        }

        // POST: Create User (Admin)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUser(AdminCreateUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var existingUser = await _userManager.FindByEmailAsync(model.Email);
            if (existingUser != null)
            {
                ModelState.AddModelError("Email", "A user with this email already exists.");
                return View(model);
            }

            var user = new ApplicationUser
            {
                UserName = model.Email,
                Email = model.Email,
                FirstName = model.FirstName,
                LastName = model.LastName,
                ICNumber = model.ICNumber,
                Gender = model.Gender,
                DateOfBirth = model.DateOfBirth,
                IsActive = true,
                CreatedAt = DateTime.Now
            };

            var result = await _userManager.CreateAsync(user, model.Password);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("", error.Description);
                }
                return View(model);
            }

            await _userManager.AddToRoleAsync(user, model.Role);

            if (model.Role == "Doctor")
            {
                var doctor = new Doctor
                {
                    UserId = user.Id,
                    Specialization = model.Specialization ?? "General",
                    Department = model.Department ?? "General",
                    LicenseNumber = model.LicenseNumber ?? "PENDING",
                    IsVerified = true,
                    VerifiedAt = DateTime.Now,
                    VerifiedBy = User.Identity.Name,
                    ConsultationFee = model.ConsultationFee > 0 ? model.ConsultationFee : 100.00m,
                    YearsOfExperience = model.YearsOfExperience,
                    Bio = model.Bio ?? string.Empty,
                    ClinicName = "MediCloud Hospital",
                    ClinicAddress = "123 Jalan Medik, 47100 Puchong",
                    ClinicPhone = "03-1234 5678"
                };
                _context.Doctors.Add(doctor);
            }

            await _context.SaveChangesAsync();

            TempData["Success"] = $"{model.Role} created successfully!";
            return RedirectToAction("Users");
        }

        // GET: NCD Dashboard
        public async Task<IActionResult> NcdDashboard()
        {
            var fiveDaysAgo = DateTime.Now.AddDays(-5);

            var highRiskPatients = await _context.Patients
                .Include(p => p.User)
                .Where(p => p.IsHighRiskNCD == true)
                .OrderBy(p => p.User.LastName)
                .ToListAsync();

            // Calculate overdue status for each patient
            ViewBag.OverdueCount = highRiskPatients
                .Count(p => p.LastFollowUpDate == null || p.LastFollowUpDate < fiveDaysAgo);

            return View(highRiskPatients);
        }

        // POST: Send Follow-up Message to High-Risk Patient
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendFollowUp(int patientId)
        {
            var patient = await _context.Patients
                .Include(p => p.User)
                .FirstOrDefaultAsync(p => p.Id == patientId);

            if (patient == null)
            {
                return NotFound();
            }

            // ✅ Update the last follow-up date
            patient.LastFollowUpDate = DateTime.Now;

            // ✅ Simulate sending a follow-up message
            var message = $@"
                📋 Follow-Up Reminder - MediCloud Hospital

                Dear {patient.User?.FirstName} {patient.User?.LastName},

                We noticed you were diagnosed with a chronic condition.
                To help you manage your health, we would like to schedule
                a follow-up appointment.

                Please book an appointment here:
                https://medicloud.com/book

                Or call us at: 03-1234 5678

                Thank you,
                MediCloud Hospital
            ";

            await _context.SaveChangesAsync();

            TempData["Success"] = $"Follow-up message sent to {patient.User?.FirstName} {patient.User?.LastName}!";
            return RedirectToAction("NcdDashboard");
        }

        // GET: Insurance Analytics
        public async Task<IActionResult> InsuranceAnalytics()
        {
            // Get all patients with insurance
            var patients = await _context.Patients
                .Where(p => !string.IsNullOrEmpty(p.InsuranceProvider))
                .ToListAsync();

            // Group by insurance provider
            var insuranceGroups = patients
                .GroupBy(p => p.InsuranceProvider)
                .Select(g => new InsuranceAnalyticsViewModel
                {
                    Provider = g.Key,
                    PatientCount = g.Count(),
                    Percentage = (double)g.Count() / patients.Count * 100
                })
                .OrderByDescending(g => g.PatientCount)
                .ToList();

            var totalPatients = await _context.Patients.CountAsync();
            var patientsWithInsurance = patients.Count;
            var patientsWithoutInsurance = totalPatients - patientsWithInsurance;

            ViewBag.TotalPatients = totalPatients;
            ViewBag.PatientsWithInsurance = patientsWithInsurance;
            ViewBag.PatientsWithoutInsurance = patientsWithoutInsurance;

            // ✅ NEW: Load insurance providers for the list
            var allProviders = await _context.InsuranceProviders
                .OrderBy(p => p.Name)
                .ToListAsync();

            ViewBag.InsuranceProviders = allProviders;

            // ✅ NEW: Get patient count for each provider
            var patientCounts = new Dictionary<string, int>();
            foreach (var provider in allProviders)
            {
                var count = await _context.Patients
                    .CountAsync(p => p.InsuranceProvider == provider.Name);
                patientCounts[provider.Name] = count;
            }
            ViewBag.PatientCounts = patientCounts;

            return View(insuranceGroups);
        }

        public async Task<IActionResult> InsuranceList()
        {
            var providers = await _context.InsuranceProviders
                .OrderBy(p => p.Name)
                .ToListAsync();

            var viewModels = new List<InsuranceProviderViewModel>();

            foreach (var provider in providers)
            {
                var patientCount = await _context.Patients
                    .CountAsync(p => p.InsuranceProvider == provider.Name);

                viewModels.Add(new InsuranceProviderViewModel
                {
                    Id = provider.Id,
                    Name = provider.Name,
                    Code = provider.Code,
                    IsActive = provider.IsActive,
                    PatientCount = patientCount,
                    CreatedAt = provider.CreatedAt
                });
            }

            return View(viewModels);
        }


        // POST: Add Insurance Provider
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddInsuranceProvider(string name, string code)
        {
            if (string.IsNullOrEmpty(name))
            {
                TempData["Error"] = "Provider name is required.";
                return RedirectToAction("InsuranceAnalytics");
            }

            var existing = await _context.InsuranceProviders
                .FirstOrDefaultAsync(p => p.Name == name);

            if (existing != null)
            {
                TempData["Error"] = $"Provider '{name}' already exists.";
                return RedirectToAction("InsuranceAnalytics");
            }

            var provider = new InsuranceProvider
            {
                Name = name,
                Code = code ?? name.Substring(0, 2).ToUpper(),
                IsActive = true,
                CreatedAt = DateTime.Now
            };

            _context.InsuranceProviders.Add(provider);
            await _context.SaveChangesAsync();

            TempData["Success"] = $"Provider '{name}' added successfully!";
            return RedirectToAction("InsuranceAnalytics");
        }


    }
}