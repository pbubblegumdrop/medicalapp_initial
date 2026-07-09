using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using medicalapp.Services;

namespace medicalapp.Controllers
{
    public class AccountController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IUserService _userService;

        public AccountController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IUserService userService)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _userService = userService;
        }

        [HttpGet]
        public async Task<IActionResult> Register()
        {
            ViewBag.InsuranceProviders = await _userService.GetActiveInsuranceProvidersAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Register(RegisterViewModel model)
        {
            if (ModelState.IsValid)
            {
                var result = await _userService.CreatePatientAsync(new CreatePatientRequest
                {
                    FirstName = model.FirstName,
                    LastName = model.LastName,
                    Email = model.Email,
                    ICNumber = model.ICNumber,
                    Gender = model.Gender,
                    DateOfBirth = model.DateOfBirth,
                    Password = model.Password,
                    EmergencyContactName = model.EmergencyContactName,
                    EmergencyContactPhone = model.EmergencyContactPhone,
                    EmergencyContactRelationship = model.EmergencyContactRelationship,
                    InsuranceProvider = model.InsuranceProvider,
                    InsurancePolicyNumber = model.InsurancePolicyNumber,
                    InsuranceExpiryDate = model.InsuranceExpiryDate
                });

                if (result.Success)
                {
                    var user = await _userManager.FindByIdAsync(result.UserId!);
                    await _signInManager.SignInAsync(user!, isPersistent: false);
                    return RedirectToAction("Index", "Home");
                }

                if (result.EmailAlreadyExists)
                {
                    ModelState.AddModelError(nameof(model.Email), "A user with this email already exists.");
                }
                else
                {
                    foreach (var error in result.Errors)
                    {
                        ModelState.AddModelError(string.Empty, error);
                    }
                }
            }

            ViewBag.InsuranceProviders = await _userService.GetActiveInsuranceProvidersAsync();
            return View(model);
        }

        [HttpGet]
        public IActionResult Login(string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Login(LoginViewModel model, string? returnUrl = null)
        {
            ViewData["ReturnUrl"] = returnUrl;

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            var result = await _signInManager.PasswordSignInAsync(
                model.Email, model.Password, model.RememberMe, lockoutOnFailure: false);

            if (!result.Succeeded)
            {
                ModelState.AddModelError(string.Empty, "Invalid login attempt.");
                return View(model);
            }

            var user = await _userManager.FindByEmailAsync(model.Email);
            var roles = await _userManager.GetRolesAsync(user!);

            if (!string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl))
            {
                return Redirect(returnUrl);
            }

            var route = RoleDashboardRoutes.FromRoles(roles);
            return RedirectToAction(route.Action, route.Controller);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Logout()
        {
            await _signInManager.SignOutAsync();
            return RedirectToAction("Index", "Home");
        }

        [Authorize]
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var viewModel = await _userService.GetUserProfileAsync(user.Id);
            return viewModel == null ? RedirectToAction(nameof(Login)) : View(viewModel);
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdateProfile(UserProfileViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            var roles = await _userManager.GetRolesAsync(user);
            var userRole = roles.FirstOrDefault();
            model.Role = userRole;

            PrepareProfileModelStateForUpdate(model);

            if (!ModelState.IsValid)
            {
                ViewBag.ActiveTab = "personal";
                return await RenderProfileAsync(model, user.Id);
            }

            var result = await _userService.UpdateUserProfileAsync(new UpdateUserProfileRequest
            {
                UserId = user.Id,
                FirstName = model.FirstName,
                LastName = model.LastName,
                PhoneNumber = model.PhoneNumber,
                Address = model.Address,
                Role = userRole,
                DoctorInfo = model.DoctorInfo,
                PatientInfo = model.PatientInfo
            });

            if (result.UserNotFound)
            {
                return RedirectToAction(nameof(Login));
            }

            if (!result.Success)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error);
                }

                ViewBag.ActiveTab = "personal";
                return await RenderProfileAsync(model, user.Id);
            }

            TempData["Success"] = "Profile updated successfully!";
            TempData["ActiveTab"] = "personal";
            return RedirectToAction(nameof(Profile));
        }

        [HttpPost]
        [Authorize]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(UserProfileViewModel model)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction(nameof(Login));
            }

            ModelState.Clear();
            ValidatePasswordChange(model);

            if (!ModelState.IsValid)
            {
                ViewBag.ActiveTab = "security";
                return await RenderProfileAsync(model, user.Id, preservePasswordFields: true);
            }

            var result = await _userService.ChangePasswordAsync(
                user.Id,
                model.CurrentPassword!,
                model.NewPassword!);

            if (result.UserNotFound)
            {
                return RedirectToAction(nameof(Login));
            }

            if (!result.Success)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error);
                }

                ViewBag.ActiveTab = "security";
                return await RenderProfileAsync(model, user.Id, preservePasswordFields: true);
            }

            TempData["Success"] = "Password changed successfully!";
            TempData["ActiveTab"] = "security";
            return RedirectToAction(nameof(Profile));
        }

        private void PrepareProfileModelStateForUpdate(UserProfileViewModel model)
        {
            if (string.IsNullOrEmpty(model.NewPassword) && string.IsNullOrEmpty(model.CurrentPassword))
            {
                ModelState.Remove(nameof(model.CurrentPassword));
                ModelState.Remove(nameof(model.NewPassword));
                ModelState.Remove(nameof(model.ConfirmPassword));
            }

            var userRole = model.Role;
            if (userRole != "Doctor")
            {
                foreach (var key in ModelState.Keys.Where(k => k.StartsWith("DoctorInfo.")).ToList())
                {
                    ModelState.Remove(key);
                }
            }

            if (userRole != "Patient")
            {
                foreach (var key in ModelState.Keys.Where(k => k.StartsWith("PatientInfo.")).ToList())
                {
                    ModelState.Remove(key);
                }
            }

            foreach (var key in ModelState.Keys
                .Where(k => k.Contains(".User") || k.Contains(".Appointments") || k.Contains(".UserId"))
                .ToList())
            {
                ModelState.Remove(key);
            }
        }

        private void ValidatePasswordChange(UserProfileViewModel model)
        {
            if (string.IsNullOrEmpty(model.CurrentPassword))
            {
                ModelState.AddModelError(nameof(model.CurrentPassword), "Current password is required.");
            }

            if (string.IsNullOrEmpty(model.NewPassword))
            {
                ModelState.AddModelError(nameof(model.NewPassword), "New password is required.");
            }

            if (model.NewPassword != model.ConfirmPassword)
            {
                ModelState.AddModelError(nameof(model.ConfirmPassword), "The new password and confirmation password do not match.");
            }
        }

        private async Task<IActionResult> RenderProfileAsync(
            UserProfileViewModel submitted,
            string userId,
            bool preservePasswordFields = false)
        {
            var profile = await _userService.GetUserProfileAsync(userId);
            if (profile == null)
            {
                return RedirectToAction(nameof(Login));
            }

            profile.FirstName = submitted.FirstName;
            profile.LastName = submitted.LastName;
            profile.PhoneNumber = submitted.PhoneNumber;
            profile.Address = submitted.Address;

            if (preservePasswordFields)
            {
                profile.CurrentPassword = submitted.CurrentPassword;
                profile.NewPassword = submitted.NewPassword;
                profile.ConfirmPassword = submitted.ConfirmPassword;
            }

            if (submitted.DoctorInfo != null)
            {
                profile.DoctorInfo = submitted.DoctorInfo;
            }

            if (submitted.PatientInfo != null)
            {
                profile.PatientInfo = submitted.PatientInfo;
            }

            return View("Profile", profile);
        }
    }
}
