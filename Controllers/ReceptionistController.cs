using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using medicalapp.Services;

namespace medicalapp.Controllers
{
    [Authorize(Roles = "Receptionist")]
    public class ReceptionistController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IAppointmentService _appointmentService;
        private readonly IInvoiceService _invoiceService;
        private readonly IUserService _userService;
        private readonly IScheduleService _scheduleService;

        public ReceptionistController(
            UserManager<ApplicationUser> userManager,
            IAppointmentService appointmentService,
            IInvoiceService invoiceService,
            IUserService userService,
            IScheduleService scheduleService)
        {
            _userManager = userManager;
            _appointmentService = appointmentService;
            _invoiceService = invoiceService;
            _userService = userService;
            _scheduleService = scheduleService;
        }

        public async Task<IActionResult> Dashboard()
        {
            var data = await _appointmentService.GetReceptionistDashboardAsync();
            return View(data.ViewModel);
        }

        public async Task<IActionResult> BookAppointment()
        {
            var viewModel = await _appointmentService.BuildBookingFormAsync();
            return View(viewModel);
        }

        [HttpGet]
        public async Task<IActionResult> GetAvailableSlots(int doctorId, DateTime date)
        {
            var slots = await _scheduleService.GetAvailableSlotsAsync(doctorId, date);
            return Json(slots.Select(s => new { value = s.Value, label = s.Label }));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BookAppointment(ReceptionistBookAppointmentViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await _appointmentService.PopulateBookingFormAsync(model);
                return View(model);
            }

            var user = await _userManager.GetUserAsync(User);

            var result = await _appointmentService.BookAsync(new BookAppointmentRequest
            {
                PatientId = model.PatientId,
                DoctorId = model.DoctorId,
                AppointmentDate = model.AppointmentDate,
                Type = model.Type ?? "In-Person",
                ReasonForVisit = model.ReasonForVisit ?? string.Empty,
                Symptoms = model.Symptoms ?? string.Empty,
                CreatedBy = user?.Id ?? "system"
            });

            if (result.DoctorNotFound)
            {
                ModelState.AddModelError(string.Empty, "Selected doctor not found.");
                await _appointmentService.PopulateBookingFormAsync(model);
                return View(model);
            }

            if (result.InvalidSlot)
            {
                ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "The selected time slot is not available.");
                await _appointmentService.PopulateBookingFormAsync(model);
                return View(model);
            }

            TempData["Success"] = "Appointment booked successfully!";
            return RedirectToAction(nameof(AllAppointments));
        }

        public async Task<IActionResult> AllAppointments(string status = "all")
        {
            var appointments = await _appointmentService.ListAllAsync(status);

            ViewBag.CurrentStatus = status;
            return View(appointments);
        }

        public async Task<IActionResult> RegisterPatient()
        {
            ViewBag.InsuranceProviders = await _userService.GetActiveInsuranceProvidersAsync();
            return View();
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RegisterPatient(ReceptionistRegisterPatientViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.InsuranceProviders = await _userService.GetActiveInsuranceProvidersAsync();
                return View(model);
            }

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

            if (result.EmailAlreadyExists)
            {
                ModelState.AddModelError(nameof(model.Email), "A user with this email already exists.");
                ViewBag.InsuranceProviders = await _userService.GetActiveInsuranceProvidersAsync();
                return View(model);
            }

            if (!result.Success)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error);
                }

                ViewBag.InsuranceProviders = await _userService.GetActiveInsuranceProvidersAsync();
                return View(model);
            }

            TempData["Success"] = "Patient registered successfully!";
            return RedirectToAction(nameof(Dashboard));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckIn(int id)
        {
            var result = await _appointmentService.CheckInAsync(id, User.Identity?.Name ?? string.Empty);
            if (result.NotFound)
            {
                return NotFound();
            }

            TempData["Success"] = "Patient checked in successfully!";
            return RedirectToAction(nameof(Dashboard));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CheckOut(int id)
        {
            var result = await _appointmentService.CheckOutAsync(id, User.Identity?.Name ?? string.Empty);
            if (result.NotFound)
            {
                return NotFound();
            }

            if (result.InvalidStatus)
            {
                TempData["Error"] = "Cannot check out an appointment that is already completed or cancelled.";
                return RedirectToAction(nameof(Dashboard));
            }

            TempData["Success"] = "Patient checked out successfully!";
            return RedirectToAction(nameof(Dashboard));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RecordConsent(int id, string method)
        {
            var result = await _userService.RecordConsentAsync(
                id,
                method,
                User.Identity?.Name ?? string.Empty);

            if (result.NotFound)
            {
                return NotFound();
            }

            TempData["Success"] = "Patient consent recorded successfully!";
            return RedirectToAction(nameof(Invoices));
        }

        public async Task<IActionResult> Invoices(string status = "all", string searchTerm = null)
        {
            var viewModel = await _invoiceService.GetListPageAsync(
                new InvoiceListFilter
                {
                    Status = status,
                    SearchTerm = searchTerm
                },
                InvoiceListPageKind.Receptionist);

            return View(viewModel);
        }

        public async Task<IActionResult> GenerateInvoice(int appointmentId)
        {
            var result = await _invoiceService.GenerateForAppointmentAsync(new GenerateInvoiceRequest
            {
                AppointmentId = appointmentId,
                CreatedBy = User.Identity?.Name ?? string.Empty
            });

            if (result.AppointmentNotFound)
            {
                return NotFound();
            }

            return RedirectToAction(nameof(InvoiceDetails), new { id = result.InvoiceId });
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

            TempData["Success"] = $"Invoice marked as paid. Payment Method: {paymentMethod}";
            return RedirectToAction(nameof(InvoiceDetails), new { id });
        }

        public async Task<IActionResult> InvoiceDetails(int id)
        {
            var viewModel = await _invoiceService.GetDetailsPageAsync(id, InvoiceDetailsPageKind.Receptionist);
            if (viewModel == null)
            {
                return NotFound();
            }

            return View(viewModel);
        }

        public async Task<IActionResult> AppointmentDetails(int id)
        {
            var appointment = await _appointmentService.GetDetailsAsync(id);
            if (appointment == null)
            {
                return NotFound();
            }

            var viewModel = AppointmentDetailsViewModel.FromAppointment(
                appointment,
                AppointmentDetailsAudience.Receptionist,
                _appointmentService.CanCancel);

            return View(viewModel);
        }

        public async Task<IActionResult> CancelAppointment(int id)
        {
            var appointment = await _appointmentService.GetDetailsAsync(id);
            if (appointment == null)
            {
                return NotFound();
            }

            if (!_appointmentService.CanCancel(appointment.Status))
            {
                TempData["Error"] = "Cannot cancel an appointment that is already completed or cancelled.";
                return RedirectToAction(nameof(AllAppointments));
            }

            return View(appointment);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelAppointment(int id, string cancellationReason)
        {
            var result = await _appointmentService.CancelByStaffAsync(
                id,
                cancellationReason,
                User.Identity?.Name ?? string.Empty);

            if (result.NotFound)
            {
                return NotFound();
            }

            if (result.InvalidStatus)
            {
                TempData["Error"] = "Cannot cancel an appointment that is already completed or cancelled.";
                return RedirectToAction(nameof(AllAppointments));
            }

            TempData["Success"] = "Appointment cancelled successfully!";
            return RedirectToAction(nameof(AllAppointments));
        }

        public async Task<IActionResult> RescheduleAppointment(int id)
        {
            var viewModel = await _appointmentService.BuildRescheduleViewModelAsync(id);
            if (viewModel == null)
            {
                var appointment = await _appointmentService.GetDetailsAsync(id);
                if (appointment == null)
                {
                    return NotFound();
                }

                TempData["Error"] = "Cannot reschedule an appointment that is already completed or cancelled.";
                return RedirectToAction(nameof(AllAppointments));
            }

            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RescheduleAppointment(RescheduleAppointmentViewModel model)
        {
            if (!ModelState.IsValid)
            {
                await _appointmentService.PopulateRescheduleDisplayAsync(model);
                return View(model);
            }

            if (model.NewEndTime <= model.NewStartTime)
            {
                ModelState.AddModelError(string.Empty, "End time must be after start time.");
                await _appointmentService.PopulateRescheduleDisplayAsync(model);
                return View(model);
            }

            var result = await _appointmentService.RescheduleAsync(new RescheduleAppointmentRequest
            {
                AppointmentId = model.AppointmentId,
                NewAppointmentDate = model.NewAppointmentDate,
                NewStartTime = model.NewStartTime.ToTimeSpan(),
                NewEndTime = model.NewEndTime.ToTimeSpan(),
                UpdatedBy = User.Identity?.Name ?? string.Empty,
                Audience = RescheduleAudience.Staff
            });

            if (result.NotFound)
            {
                return NotFound();
            }

            if (result.InvalidStatus)
            {
                TempData["Error"] = "Cannot reschedule an appointment that is already completed or cancelled.";
                return RedirectToAction(nameof(AllAppointments));
            }

            if (result.SlotConflict)
            {
                ModelState.AddModelError(string.Empty, "The selected time slot is already booked. Please choose a different time.");
                await _appointmentService.PopulateRescheduleDisplayAsync(model);
                return View(model);
            }

            TempData["Success"] = "Appointment rescheduled successfully!";
            return RedirectToAction(nameof(AllAppointments));
        }

        public async Task<IActionResult> UpdatePatient(int id)
        {
            var viewModel = await _userService.GetUpdatePatientDemographicsAsync(id);
            if (viewModel == null)
            {
                return NotFound();
            }

            ViewBag.InsuranceProviders = await _userService.GetActiveInsuranceProvidersAsync();
            return View(viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> UpdatePatient(UpdatePatientDemographicsViewModel model)
        {
            if (!ModelState.IsValid)
            {
                ViewBag.InsuranceProviders = await _userService.GetActiveInsuranceProvidersAsync();
                return View(model);
            }

            var result = await _userService.UpdatePatientDemographicsAsync(new UpdatePatientDemographicsRequest
            {
                PatientId = model.PatientId,
                PhoneNumber = model.PhoneNumber,
                Email = model.Email,
                EmergencyContactName = model.EmergencyContactName,
                EmergencyContactPhone = model.EmergencyContactPhone,
                EmergencyContactRelationship = model.EmergencyContactRelationship,
                InsuranceProvider = model.InsuranceProvider,
                InsurancePolicyNumber = model.InsurancePolicyNumber,
                InsuranceExpiryDate = model.InsuranceExpiryDate
            });

            if (result.NotFound)
            {
                return NotFound();
            }

            TempData["Success"] = "Patient demographics updated successfully!";
            return RedirectToAction(nameof(PatientLookup));
        }

        public async Task<IActionResult> PatientDetails(int id)
        {
            var patient = await _userService.GetPatientByIdAsync(id);
            return patient == null ? NotFound() : View(patient);
        }

        public async Task<IActionResult> PatientLookup(string searchTerm = null)
        {
            var patients = await _userService.SearchPatientsAsync(searchTerm);

            ViewBag.SearchTerm = searchTerm;
            return View(patients);
        }

        public async Task<IActionResult> BookReferredAppointment(int patientId, int doctorId)
        {
            var viewModel = await _appointmentService.BuildReferredBookingViewModelAsync(patientId, doctorId);
            return viewModel == null
                ? NotFound()
                : View("~/Views/Shared/Appointments/BookReferredAppointment.cshtml", viewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BookReferredAppointment(ReceptionistBookAppointmentViewModel model)
        {
            const string referredView = "~/Views/Shared/Appointments/BookReferredAppointment.cshtml";

            if (!ModelState.IsValid)
            {
                await _appointmentService.PopulateReferredBookingNamesAsync(model);
                return View(referredView, model);
            }

            var user = await _userManager.GetUserAsync(User);

            var result = await _appointmentService.BookAsync(new BookAppointmentRequest
            {
                PatientId = model.PatientId,
                DoctorId = model.DoctorId,
                AppointmentDate = model.AppointmentDate,
                Type = model.Type,
                ReasonForVisit = model.ReasonForVisit ?? "Referred by another doctor",
                CreatedBy = user?.Id ?? "system"
            });

            if (result.DoctorNotFound)
            {
                ModelState.AddModelError(string.Empty, "Selected doctor not found.");
                await _appointmentService.PopulateReferredBookingNamesAsync(model);
                return View(referredView, model);
            }

            if (result.InvalidSlot)
            {
                ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "The selected time slot is not available.");
                await _appointmentService.PopulateReferredBookingNamesAsync(model);
                return View(referredView, model);
            }

            TempData["Success"] = $"Appointment booked successfully with {model.DoctorName}!";
            return RedirectToAction(nameof(AllAppointments));
        }
    }
}
