using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Authorization;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using medicalapp.Data;
using System.Threading.Tasks;
using System.Linq;
using Microsoft.EntityFrameworkCore;

namespace medicalapp.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly ApplicationDbContext _context;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            RoleManager<IdentityRole> roleManager,
            ApplicationDbContext context)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _context = context;
        }

        // [HttpGet]
        // public IActionResult Register()
        // {
        //     return View();
        // }

        [HttpGet]
        public async Task<IActionResult> Register()
        {
            // ✅ Load insurance providers for the dropdown
            ViewBag.InsuranceProviders = await _context.InsuranceProviders
                .Where(p => p.IsActive)
                .OrderBy(p => p.Name)
                .ToListAsync();

            return View();
        }


        [HttpPost]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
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

                if (result.Succeeded)
                {
                    await _userManager.AddToRoleAsync(user, "Patient");

                    var patient = new Patient
                    {
                        UserId = user.Id,
                        EmergencyContactName = model.EmergencyContactName,
                        EmergencyContactPhone = model.EmergencyContactPhone,
                        EmergencyContactRelationship = model.EmergencyContactRelationship,
                        InsuranceProvider = model.InsuranceProvider,
                        InsurancePolicyNumber = model.InsurancePolicyNumber,
                        InsuranceExpiryDate = model.InsuranceExpiryDate,
                        CreatedAt = DateTime.Now
                    };

                    _context.Patients.Add(patient);
                    await _context.SaveChangesAsync();

                    await _signInManager.SignInAsync(user, isPersistent: false);
                    return RedirectToAction("Index", "Home");
                }

                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
            }

            // Repopulate insurance providers
            ViewBag.InsuranceProviders = await _context.InsuranceProviders
                .Where(p => p.IsActive)
                .OrderBy(p => p.Name)
                .ToListAsync();

            return View(model);
        }
        // [HttpPost]
        // [ValidateAntiForgeryToken]
        // public async Task<IActionResult> Register(RegisterViewModel model)
        // {
        //     if (ModelState.IsValid)
        //     {
        //         var user = new ApplicationUser
        //         {
        //             UserName = model.Email,
        //             Email = model.Email,
        //             FirstName = model.FirstName,
        //             LastName = model.LastName,
        //             ICNumber = model.ICNumber,
        //             Gender = model.Gender,
        //             DateOfBirth = model.DateOfBirth,
        //             ProfileImageUrl = "", // Add this line - empty string instead of null
        //             CreatedAt = DateTime.Now,
        //             IsActive = true
        //         };

        //         var result = await _userManager.CreateAsync(user, model.Password);

        //         if (result.Succeeded)
        //         {
        //             // Assign "Patient" role
        //             if (!await _roleManager.RoleExistsAsync("Patient"))
        //             {
        //                 await _roleManager.CreateAsync(new IdentityRole("Patient"));
        //             }
        //             await _userManager.AddToRoleAsync(user, "Patient");

        //             // Create Patient profile
        //             var patient = new Patient
        //             {
        //                 UserId = user.Id,
        //                 CreatedAt = DateTime.Now
        //             };
        //             _context.Patients.Add(patient);
        //             await _context.SaveChangesAsync();

        //             // Sign in the user
        //             await _signInManager.SignInAsync(user, isPersistent: false);

        //             // Redirect to home or patient dashboard
        //             return RedirectToAction("Index", "Home");
        //         }

        //         foreach (var error in result.Errors)
        //         {
        //             ModelState.AddModelError(string.Empty, error.Description);
        //         }
        //     }
        //     return View(model);
        // }

        [HttpGet]
        public IActionResult Login(string returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (ModelState.IsValid)
            {
                var result = await _signInManager.PasswordSignInAsync(
                    model.Email, model.Password, model.RememberMe, lockoutOnFailure: false);

                if (result.Succeeded)
                {
                    // Get user roles to redirect appropriately
                    var user = await _userManager.FindByEmailAsync(model.Email);
                    var roles = await _userManager.GetRolesAsync(user);

                    if (roles.Contains("Admin"))
                        return RedirectToAction("Dashboard", "Admin");
                    else if (roles.Contains("Doctor"))
                        return RedirectToAction("Dashboard", "Doctor");
                    else if (roles.Contains("Receptionist"))
                        return RedirectToAction("Dashboard", "Receptionist");
                    else
                        return RedirectToAction("Dashboard", "Patient");
                }
                else
                {
                    ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                }
            }
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        // GET: Account Profile
        [Authorize]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault();

            var viewModel = new UserProfileViewModel
            {
                UserId = user.Id,
                Email = user.Email,
                FirstName = user.FirstName,
                LastName = user.LastName,
                PhoneNumber = user.PhoneNumber,
                Address = user.Address,
                ICNumber = user.ICNumber,
                DateOfBirth = user.DateOfBirth,
                Gender = user.Gender,
                Role = role
            };

            if (role == "Doctor")
            {
                viewModel.DoctorInfo = await _context.Doctors
                    .FirstOrDefaultAsync(d => d.UserId == user.Id);
            }
            else if (role == "Patient")
            {
                viewModel.PatientInfo = await _context.Patients
                    .FirstOrDefaultAsync(p => p.UserId == user.Id);
                
                if (viewModel.PatientInfo != null)
                {
                    viewModel.Appointments = await _context.Appointments
                        .Include(a => a.Doctor)
                            .ThenInclude(d => d.User)
                        .Where(a => a.PatientId == viewModel.PatientInfo.Id && (a.Status == "Completed" || a.Status == "Confirmed"))
                        .OrderByDescending(a => a.AppointmentDate)
                        .ToListAsync();
                }
            }

            return View(viewModel);
        }

        private async Task PopulateProfileData(UserProfileViewModel model, ApplicationUser user, string role)
        {
            model.Role = role;
            model.Email = user.Email;
            model.ICNumber = user.ICNumber;
            model.DateOfBirth = user.DateOfBirth;
            model.Gender = user.Gender;

            if (role == "Doctor")
            {
                model.DoctorInfo = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
            }
            else if (role == "Patient")
            {
                model.PatientInfo = await _context.Patients.FirstOrDefaultAsync(p => p.UserId == user.Id);
                if (model.PatientInfo != null)
                {
                    model.Appointments = await _context.Appointments
                        .Include(a => a.Doctor).ThenInclude(d => d.User)
                        .Where(a => a.PatientId == model.PatientInfo.Id && (a.Status == "Completed" || a.Status == "Confirmed"))
                        .OrderByDescending(a => a.AppointmentDate)
                        .ToListAsync();
                }
            }
        }

        // POST: Update Account Profile
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(UserProfileViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Remove password validations from ModelState if user is not changing password
            if (string.IsNullOrEmpty(model.NewPassword) && string.IsNullOrEmpty(model.CurrentPassword))
            {
                ModelState.Remove("CurrentPassword");
                ModelState.Remove("NewPassword");
                ModelState.Remove("ConfirmPassword");
            }

            // Remove all validation errors for DoctorInfo/PatientInfo that do not belong to the current user's role
            var roles = await _userManager.GetRolesAsync(user);
            var userRole = roles.FirstOrDefault();

            if (userRole != "Doctor")
            {
                var doctorKeys = ModelState.Keys.Where(k => k.StartsWith("DoctorInfo.")).ToList();
                foreach (var key in doctorKeys)
                {
                    ModelState.Remove(key);
                }
            }
            if (userRole != "Patient")
            {
                var patientKeys = ModelState.Keys.Where(k => k.StartsWith("PatientInfo.")).ToList();
                foreach (var key in patientKeys)
                {
                    ModelState.Remove(key);
                }
            }

            // Also, clean up database foreign keys/nested model validation errors that shouldn't block basic updates
            var nestedKeys = ModelState.Keys.Where(k => k.Contains(".User") || k.Contains(".Appointments") || k.Contains(".UserId")).ToList();
            foreach (var key in nestedKeys)
            {
                ModelState.Remove(key);
            }

            if (!ModelState.IsValid)
            {
                ViewBag.ActiveTab = "personal";
                await PopulateProfileData(model, user, userRole);
                return View("Profile", model);
            }

            // Update common fields
            user.FirstName = model.FirstName;
            user.LastName = model.LastName;
            user.PhoneNumber = model.PhoneNumber;
            user.Address = model.Address;

            var updateResult = await _userManager.UpdateAsync(user);
            if (!updateResult.Succeeded)
            {
                foreach (var error in updateResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                ViewBag.ActiveTab = "personal";
                await PopulateProfileData(model, user, userRole);
                return View("Profile", model);
            }

            // Update role-specific fields
            var rolesList = await _userManager.GetRolesAsync(user);
            var currentRole = rolesList.FirstOrDefault();

            if (currentRole == "Doctor" && model.DoctorInfo != null)
            {
                var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
                if (doctor != null)
                {
                    doctor.Specialization = model.DoctorInfo.Specialization;
                    doctor.YearsOfExperience = model.DoctorInfo.YearsOfExperience;
                    doctor.ConsultationFee = model.DoctorInfo.ConsultationFee;
                    doctor.LicenseNumber = model.DoctorInfo.LicenseNumber;
                    doctor.Department = model.DoctorInfo.Department;
                    _context.Doctors.Update(doctor);
                    await _context.SaveChangesAsync();
                }
            }
            else if (currentRole == "Patient" && model.PatientInfo != null)
            {
                var patient = await _context.Patients.FirstOrDefaultAsync(p => p.UserId == user.Id);
                if (patient != null)
                {
                    patient.EmergencyContactName = model.PatientInfo.EmergencyContactName;
                    patient.EmergencyContactPhone = model.PatientInfo.EmergencyContactPhone;
                    patient.EmergencyContactRelationship = model.PatientInfo.EmergencyContactRelationship;
                    _context.Patients.Update(patient);
                    await _context.SaveChangesAsync();
                }
            }

            TempData["Success"] = "Profile updated successfully!";
            TempData["ActiveTab"] = "personal";
            return RedirectToAction("Profile");
        }

        // POST: Change Password
        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(UserProfileViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }

            // Manually validate only password fields
            ModelState.Clear();
            if (string.IsNullOrEmpty(model.CurrentPassword))
            {
                ModelState.AddModelError("CurrentPassword", "Current password is required.");
            }
            if (string.IsNullOrEmpty(model.NewPassword))
            {
                ModelState.AddModelError("NewPassword", "New password is required.");
            }
            if (model.NewPassword != model.ConfirmPassword)
            {
                ModelState.AddModelError("ConfirmPassword", "The new password and confirmation password do not match.");
            }

            var roles = await _userManager.GetRolesAsync(user);
            var userRole = roles.FirstOrDefault();

            if (!ModelState.IsValid)
            {
                // Reload view model properties
                model.FirstName = user.FirstName;
                model.LastName = user.LastName;
                model.PhoneNumber = user.PhoneNumber;
                model.Address = user.Address;
                ViewBag.ActiveTab = "security";
                await PopulateProfileData(model, user, userRole);
                return View("Profile", model);
            }

            var changePasswordResult = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (!changePasswordResult.Succeeded)
            {
                foreach (var error in changePasswordResult.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }

                // Reload view model properties
                model.FirstName = user.FirstName;
                model.LastName = user.LastName;
                model.PhoneNumber = user.PhoneNumber;
                model.Address = user.Address;
                ViewBag.ActiveTab = "security";
                await PopulateProfileData(model, user, userRole);
                return View("Profile", model);
            }

            TempData["Success"] = "Password changed successfully!";
            TempData["ActiveTab"] = "security";
            return RedirectToAction("Profile");
        }
    }
}