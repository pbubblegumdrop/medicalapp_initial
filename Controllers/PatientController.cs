using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using medicalapp.Services;

namespace medicalapp.Controllers
{
    [Authorize(Roles = "Patient")]
    public class PatientController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IAppointmentService _appointmentService;
        private readonly IInvoiceService _invoiceService;
        private readonly IUserService _userService;
        private readonly IMedicalReportPdfService _medicalReportPdfService;
        private readonly IScheduleService _scheduleService;

        public PatientController(
            UserManager<ApplicationUser> userManager,
            IAppointmentService appointmentService,
            IInvoiceService invoiceService,
            IUserService userService,
            IMedicalReportPdfService medicalReportPdfService,
            IScheduleService scheduleService)
        {
            _userManager = userManager;
            _appointmentService = appointmentService;
            _invoiceService = invoiceService;
            _userService = userService;
            _medicalReportPdfService = medicalReportPdfService;
            _scheduleService = scheduleService;
        }

        public async Task<IActionResult> Dashboard()
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var viewModel = await _userService.GetPatientDashboardAsync(
                context.Patient!.Id,
                $"{context.User!.FirstName} {context.User.LastName}");

            return viewModel == null
                ? RedirectToAction("Index", "Home")
                : View(viewModel);
        }

        public async Task<IActionResult> BookAppointment(int? doctorId)
        {
            var viewModel = await _appointmentService.BuildPatientBookingFormAsync(doctorId);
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
        public async Task<IActionResult> BookAppointment(BookAppointmentViewModel model)
        {
            try
            {
                if (!ModelState.IsValid)
                {
                    await _appointmentService.PopulatePatientBookingFormAsync(model);
                    return View(model);
                }

                var context = await RequirePatientAsync(loginRedirect: true);
                if (context.ErrorResult != null)
                {
                    return context.ErrorResult;
                }

                var result = await _appointmentService.BookAsync(new BookAppointmentRequest
                {
                    PatientId = context.Patient!.Id,
                    DoctorId = model.DoctorId,
                    AppointmentDate = model.AppointmentDate,
                    Type = model.Type,
                    ReasonForVisit = model.ReasonForVisit ?? string.Empty,
                    Symptoms = model.Symptoms ?? string.Empty,
                    CreatedBy = context.User!.Id
                });

                if (result.DoctorNotFound)
                {
                    ModelState.AddModelError(string.Empty, "Selected doctor not found.");
                    await _appointmentService.PopulatePatientBookingFormAsync(model);
                    return View(model);
                }

                if (result.InvalidSlot)
                {
                    ModelState.AddModelError(string.Empty, result.ErrorMessage ?? "The selected time slot is not available.");
                    await _appointmentService.PopulatePatientBookingFormAsync(model);
                    return View(model);
                }

                TempData["Success"] = "Appointment booked successfully! Please wait for doctor confirmation.";
                return RedirectToAction(nameof(Dashboard));
            }
            catch (Exception ex)
            {
                TempData["Error"] = $"Failed to book appointment: {ex.Message}";
                return RedirectToAction(nameof(Dashboard));
            }
        }

        public async Task<IActionResult> Appointments()
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var appointments = await _appointmentService.ListForPatientAsync(context.Patient!.Id);
            return View(appointments);
        }

        public async Task<IActionResult> RequestMedicalReport()
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var form = await _userService.BuildMedicalReportRequestFormAsync(context.Patient!.Id);
            if (form.PatientNotFound)
            {
                return RedirectToAction("Index", "Home");
            }

            if (form.NoEligibleDoctors)
            {
                TempData["Error"] = "You don't have any completed or confirmed appointments yet.";
                return RedirectToAction(nameof(Dashboard));
            }

            return View(form.ViewModel);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestMedicalReport(MedicalReportRequestViewModel model)
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            if (!ModelState.IsValid)
            {
                await _userService.PopulateMedicalReportRequestFormAsync(model, context.Patient!.Id);
                return View(model);
            }

            var result = await _userService.CreateMedicalReportRequestAsync(new CreateMedicalReportRequest
            {
                PatientId = context.Patient.Id,
                DoctorId = model.DoctorId,
                Reason = model.Reason,
                DateFrom = model.DateFrom,
                DateTo = model.DateTo
            });

            if (result.PatientNotFound)
            {
                return RedirectToAction("Index", "Home");
            }

            TempData["Success"] = "Your medical report request has been submitted to your selected doctor.";
            return RedirectToAction(nameof(MyMedicalReports));
        }

        public async Task<IActionResult> MyMedicalReports()
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var requests = await _userService.GetMedicalReportRequestsForPatientAsync(context.Patient!.Id);
            return View(requests);
        }

        public async Task<IActionResult> MedicalReportDetails(int id)
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var viewModel = await _userService.GetMedicalReportDetailsForPatientAsync(context.Patient!.Id, id);
            return viewModel == null ? NotFound() : View(viewModel);
        }

        public async Task<IActionResult> DownloadMedicalReport(int id)
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var request = await _userService.GetApprovedMedicalReportForDownloadAsync(context.Patient!.Id, id);
            if (request == null)
            {
                return NotFound();
            }

            var patientName = $"{context.User!.FirstName} {context.User.LastName}";
            var pdfBytes = _medicalReportPdfService.Generate(request, patientName);
            var fileName = $"medical-report-{id}-{DateTime.UtcNow:yyyyMMdd}.pdf";
            return File(pdfBytes, "application/pdf", fileName);
        }

        public async Task<IActionResult> RescheduleAppointment(int id)
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var form = await _appointmentService.BuildRescheduleViewModelForPatientAsync(id, context.Patient!.Id);
            if (form.NotFound)
            {
                return NotFound();
            }

            if (form.InvalidStatus)
            {
                TempData["Error"] = "This appointment cannot be rescheduled.";
                return RedirectToAction(nameof(Appointments));
            }

            return View(form.ViewModel);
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

            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var result = await _appointmentService.RescheduleAsync(new RescheduleAppointmentRequest
            {
                AppointmentId = model.AppointmentId,
                NewAppointmentDate = model.NewAppointmentDate,
                NewStartTime = model.NewStartTime.ToTimeSpan(),
                NewEndTime = model.NewEndTime.ToTimeSpan(),
                UpdatedBy = context.User!.Id,
                Audience = RescheduleAudience.Patient,
                PatientId = context.Patient!.Id
            });

            if (result.NotFound)
            {
                return NotFound();
            }

            if (result.InvalidStatus)
            {
                TempData["Error"] = "This appointment cannot be rescheduled.";
                return RedirectToAction(nameof(Appointments));
            }

            if (result.SlotConflict)
            {
                ModelState.AddModelError(string.Empty, "The selected time slot is already booked. Please choose a different time.");
                await _appointmentService.PopulateRescheduleDisplayAsync(model);
                return View(model);
            }

            TempData["Success"] = "Appointment rescheduled successfully! Please wait for doctor confirmation.";
            return RedirectToAction(nameof(Appointments));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelAppointment(int id, string returnTo = "Appointments")
        {
            var redirectAction = string.Equals(returnTo, "Dashboard", StringComparison.OrdinalIgnoreCase)
                ? nameof(Dashboard)
                : nameof(Appointments);

            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var result = await _appointmentService.CancelByPatientAsync(
                id,
                context.Patient!.Id,
                context.User!.Id);

            if (result.NotFound)
            {
                return NotFound();
            }

            if (result.InvalidStatus)
            {
                TempData["Error"] = "This appointment cannot be cancelled.";
                return RedirectToAction(redirectAction);
            }

            TempData["Success"] = "Appointment cancelled successfully!";
            return RedirectToAction(redirectAction);
        }

        public IActionResult Profile()
        {
            return RedirectToAction("Profile", "Account");
        }

        public async Task<IActionResult> AppointmentDetails(int id)
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var appointment = await _appointmentService.GetForPatientAsync(
                id,
                context.Patient!.Id,
                includePrescriptions: true);

            if (appointment == null)
            {
                return NotFound();
            }

            var viewModel = AppointmentDetailsViewModel.FromAppointment(
                appointment,
                AppointmentDetailsAudience.Patient,
                _appointmentService.CanCancel);

            return View(viewModel);
        }

        public async Task<IActionResult> MyInvoices()
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var viewModel = await _invoiceService.GetListPageAsync(
                new InvoiceListFilter
                {
                    PatientId = context.Patient!.Id
                },
                InvoiceListPageKind.Patient);

            return View(viewModel);
        }

        public async Task<IActionResult> InvoiceDetails(int id)
        {
            var context = await RequirePatientAsync();
            if (context.ErrorResult != null)
            {
                return context.ErrorResult;
            }

            var viewModel = await _invoiceService.GetDetailsPageAsync(
                id,
                InvoiceDetailsPageKind.Patient,
                context.Patient!.Id);

            return viewModel == null ? NotFound() : View(viewModel);
        }

        private async Task<PatientActionContext> RequirePatientAsync(bool loginRedirect = false)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return new PatientActionContext
                {
                    ErrorResult = loginRedirect
                        ? RedirectToAction("Login", "Account")
                        : RedirectToAction("Index", "Home")
                };
            }

            var lookup = await _userService.GetPatientContextAsync(user.Id);
            if (lookup.UserNotFound)
            {
                return new PatientActionContext
                {
                    ErrorResult = loginRedirect
                        ? RedirectToAction("Login", "Account")
                        : RedirectToAction("Index", "Home")
                };
            }

            if (lookup.PatientNotFound)
            {
                return new PatientActionContext
                {
                    User = lookup.User,
                    ErrorResult = RedirectToAction("Index", "Home")
                };
            }

            return new PatientActionContext
            {
                User = lookup.User,
                Patient = lookup.Patient
            };
        }

        private sealed class PatientActionContext
        {
            public ApplicationUser? User { get; init; }
            public Patient? Patient { get; init; }
            public IActionResult? ErrorResult { get; init; }
        }
    }
}
