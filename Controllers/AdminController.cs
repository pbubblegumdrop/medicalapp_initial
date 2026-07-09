using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using medicalapp.Models.ViewModels;
using medicalapp.Services;

namespace medicalapp.Controllers
{
    [Authorize(Roles = "Admin")]
    public class AdminController : Controller
    {
        private readonly IUserService _userService;
        private readonly IInvoiceService _invoiceService;
        private readonly IAdminService _adminService;

        public AdminController(
            IUserService userService,
            IInvoiceService invoiceService,
            IAdminService adminService)
        {
            _userService = userService;
            _invoiceService = invoiceService;
            _adminService = adminService;
        }

        public async Task<IActionResult> Dashboard()
        {
            var viewModel = await _adminService.GetDashboardAsync();
            return View(viewModel);
        }

        public async Task<IActionResult> Users(string searchTerm = null)
        {
            var result = await _userService.GetUsersAsync(searchTerm);

            ViewBag.UserRoles = result.UserRoles;
            ViewBag.SearchTerm = searchTerm;

            return View(result.Users);
        }

        public async Task<IActionResult> UserDetails(string id)
        {
            if (id == null)
            {
                return NotFound();
            }

            var viewModel = await _userService.GetUserDetailsAsync(id);
            if (viewModel == null)
            {
                return NotFound();
            }

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateRoles(string userId, List<string> roles)
        {
            var result = await _userService.UpdateRolesAsync(userId, roles);
            if (result.NotFound)
            {
                return NotFound();
            }

            TempData["Success"] = "User roles updated successfully!";
            return RedirectToAction("UserDetails", new { id = userId });
        }

        public IActionResult Settings()
        {
            return View(_adminService.GetSettings());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public IActionResult Settings(SystemSettingsViewModel model)
        {
            if (ModelState.IsValid && _adminService.TryUpdateSettings(model))
            {
                TempData["Success"] = "Settings updated successfully!";
                return RedirectToAction("Settings");
            }

            return View(model);
        }

        public async Task<IActionResult> Departments()
        {
            var departments = await _adminService.GetDepartmentsAsync();
            return View(departments.ToList());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddDepartment(string departmentName)
        {
            if (!string.IsNullOrEmpty(departmentName))
            {
                var result = await _adminService.AddDepartmentAsync(departmentName);
                if (result.AlreadyExists)
                {
                    TempData["Error"] = $"Department '{departmentName}' already exists.";
                }
                else
                {
                    TempData["Success"] = $"Department '{departmentName}' added successfully!";
                }
            }

            return RedirectToAction("Departments");
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> DeleteDepartment(string departmentName)
        {
            if (!string.IsNullOrEmpty(departmentName))
            {
                var result = await _adminService.DeleteDepartmentAsync(departmentName);
                if (result.HasAssignedDoctors)
                {
                    TempData["Error"] = $"Cannot delete '{departmentName}' - it has doctors assigned to it.";
                }
                else
                {
                    TempData["Success"] = $"Department '{departmentName}' deleted successfully!";
                }
            }

            return RedirectToAction("Departments");
        }

        public IActionResult CreateUser()
        {
            return View(new AdminCreateUserViewModel());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CreateUser(AdminCreateUserViewModel model)
        {
            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var result = await _userService.CreateStaffUserAsync(new CreateStaffUserRequest
            {
                FirstName = model.FirstName,
                LastName = model.LastName,
                Email = model.Email,
                ICNumber = model.ICNumber,
                Gender = model.Gender,
                DateOfBirth = model.DateOfBirth,
                Password = model.Password,
                Role = model.Role,
                VerifiedBy = User.Identity?.Name,
                Specialization = model.Specialization,
                Department = model.Department,
                LicenseNumber = model.LicenseNumber,
                YearsOfExperience = model.YearsOfExperience,
                ConsultationFee = model.ConsultationFee,
                Bio = model.Bio
            });

            if (result.EmailAlreadyExists)
            {
                ModelState.AddModelError("Email", "A user with this email already exists.");
                return View(model);
            }

            if (!result.Success)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError("", error);
                }

                return View(model);
            }

            TempData["Success"] = $"{model.Role} created successfully!";
            return RedirectToAction("Users");
        }

        public async Task<IActionResult> NcdDashboard()
        {
            var data = await _adminService.GetNcdDashboardAsync();
            ViewBag.OverdueCount = data.OverdueCount;
            return View(data.HighRiskPatients);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SendFollowUp(int patientId)
        {
            var result = await _adminService.SendFollowUpAsync(patientId);
            if (result.NotFound)
            {
                return NotFound();
            }

            TempData["Success"] = $"Follow-up message sent to {result.PatientName}!";
            return RedirectToAction("NcdDashboard");
        }

        public async Task<IActionResult> InsuranceAnalytics()
        {
            var data = await _adminService.GetInsuranceAnalyticsAsync();

            ViewBag.TotalPatients = data.TotalPatients;
            ViewBag.PatientsWithInsurance = data.PatientsWithInsurance;
            ViewBag.PatientsWithoutInsurance = data.PatientsWithoutInsurance;
            ViewBag.InsuranceProviders = data.Providers;
            ViewBag.PatientCounts = data.PatientCountsByProvider;

            return View(data.Groups);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AddInsuranceProvider(string name, string code)
        {
            var result = await _adminService.AddInsuranceProviderAsync(name, code);

            if (result.NameRequired)
            {
                TempData["Error"] = "Provider name is required.";
            }
            else if (result.AlreadyExists)
            {
                TempData["Error"] = $"Provider '{name}' already exists.";
            }
            else
            {
                TempData["Success"] = $"Provider '{name}' added successfully!";
            }

            return RedirectToAction("InsuranceAnalytics");
        }

        public async Task<IActionResult> Invoices(string status = "All", string lhdnStatus = "All")
        {
            var invoices = await _invoiceService.GetInvoicesAsync(new InvoiceListFilter
            {
                Status = status,
                LhdnStatus = lhdnStatus
            });

            ViewBag.SelectedStatus = status;
            ViewBag.SelectedLhdnStatus = lhdnStatus;

            return View(invoices);
        }

        public async Task<IActionResult> InvoiceDetails(int id)
        {
            var invoice = await _invoiceService.GetByIdAsync(id);
            if (invoice == null)
            {
                return NotFound();
            }

            return View(invoice);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> MarkInvoiceAsPaid(int id, string paymentMethod)
        {
            var result = await _invoiceService.MarkAsPaidAsync(id, paymentMethod);
            if (result.NotFound)
            {
                return NotFound();
            }

            TempData["Success"] = "Invoice marked as paid!";
            return RedirectToAction("InvoiceDetails", new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> SyncInvoiceWithLhdn(int id)
        {
            var result = await _invoiceService.SyncWithLhdnAsync(id);
            if (result.NotFound)
            {
                return NotFound();
            }

            TempData["Success"] = "Invoice synced with LHDN!";
            return RedirectToAction("InvoiceDetails", new { id });
        }
    }
}
