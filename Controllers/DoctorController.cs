using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using medicalapp.Services;

namespace medicalapp.Controllers;

[Authorize(Roles = "Doctor")]
public class DoctorController : Controller
{
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly IAppointmentService _appointmentService;
    private readonly IDoctorService _doctorService;
    private readonly IScheduleService _scheduleService;

    public DoctorController(
        UserManager<ApplicationUser> userManager,
        IAppointmentService appointmentService,
        IDoctorService doctorService,
        IScheduleService scheduleService)
    {
        _userManager = userManager;
        _appointmentService = appointmentService;
        _doctorService = doctorService;
        _scheduleService = scheduleService;
    }

    public async Task<IActionResult> Dashboard()
    {
        var context = await RequireDoctorAsync(loginRedirect: true);
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var data = await _doctorService.GetDashboardAsync(
            context.Doctor!.Id,
            $"Dr. {context.User!.FirstName} {context.User.LastName}",
            context.Doctor.Specialization);

        ViewBag.PendingReferrals = data.PendingReferrals;
        return View(data.ViewModel);
    }

    public async Task<IActionResult> MySchedule()
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        await _scheduleService.EnsureDefaultSchedulesAsync(context.Doctor!.Id);
        var schedules = await _scheduleService.GetDoctorSchedulesAsync(context.Doctor.Id);

        return View(new DoctorSchedulePageViewModel
        {
            DoctorName = $"Dr. {context.User!.FirstName} {context.User.LastName}",
            Schedules = schedules
        });
    }

    [HttpGet]
    public async Task<IActionResult> EditSchedule(int? id)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        DoctorScheduleFormViewModel model;
        if (id.HasValue)
        {
            var existing = await _scheduleService.GetScheduleForEditAsync(id.Value, context.Doctor!.Id);
            if (existing == null)
            {
                return NotFound();
            }

            model = existing;
        }
        else
        {
            model = new DoctorScheduleFormViewModel();
        }

        return View(model);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> SaveSchedule(DoctorScheduleFormViewModel model)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        if (!ModelState.IsValid)
        {
            return View(nameof(EditSchedule), model);
        }

        var result = await _scheduleService.SaveScheduleAsync(context.Doctor!.Id, model);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (result.Forbidden)
        {
            return Forbid();
        }

        if (!string.IsNullOrEmpty(result.ErrorMessage))
        {
            ModelState.AddModelError(string.Empty, result.ErrorMessage);
            return View(nameof(EditSchedule), model);
        }

        TempData["Success"] = model.Id.HasValue
            ? "Schedule block updated."
            : "Schedule block added.";
        return RedirectToAction(nameof(MySchedule));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> DeleteSchedule(int scheduleId)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _scheduleService.DeleteScheduleAsync(scheduleId, context.Doctor!.Id);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (result.Forbidden)
        {
            return Forbid();
        }

        TempData["Success"] = "Schedule block removed.";
        return RedirectToAction(nameof(MySchedule));
    }

    [HttpGet]
    public async Task<IActionResult> GetAvailableSlots(int doctorId, DateTime date)
    {
        var slots = await _scheduleService.GetAvailableSlotsAsync(doctorId, date);
        return Json(slots.Select(s => new { value = s.Value, label = s.Label }));
    }

    public async Task<IActionResult> Appointments(string status = "all")
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var appointments = await _appointmentService.ListForDoctorAsync(context.Doctor!.Id, status);
        ViewBag.CurrentStatus = status;
        return View(appointments);
    }

    public async Task<IActionResult> AppointmentDetails(int id)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var appointment = await _appointmentService.GetForDoctorAsync(id, context.Doctor!.Id, includePrescriptions: true);
        return appointment == null ? NotFound() : View(appointment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptAppointment(int id)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _appointmentService.ConfirmByDoctorAsync(id, context.Doctor!.Id, context.User!.Id);
        if (result.NotFound)
        {
            return NotFound();
        }

        TempData["Success"] = "Appointment confirmed successfully!";
        return RedirectToAction(nameof(AppointmentDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectAppointment(int id)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _appointmentService.RejectByDoctorAsync(id, context.Doctor!.Id, context.User!.Id);
        if (result.NotFound)
        {
            return NotFound();
        }

        TempData["Success"] = "Appointment rejected.";
        return RedirectToAction(nameof(AppointmentDetails), new { id });
    }

    public async Task<IActionResult> PatientHistory(int patientId)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var viewModel = await _doctorService.GetPatientHistoryAsync(context.Doctor!.Id, patientId);
        if (viewModel == null)
        {
            return NotFound();
        }

        ViewBag.HasActiveReferral = viewModel.HasActiveReferral;
        return View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CompleteAppointment(int id)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _appointmentService.CompleteByDoctorAsync(id, context.Doctor!.Id, context.User!.Id);
        if (result.NotFound)
        {
            return NotFound();
        }

        TempData["Success"] = "Appointment marked as completed.";
        return RedirectToAction(nameof(AppointmentDetails), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateClinicalNotes(
        int id,
        string diagnosis,
        string treatmentPlan,
        string clinicalNotes,
        string privateNotes,
        string bloodType,
        string chronicConditions,
        string allergies,
        IFormFile medicalFile,
        string recordTitle,
        string recordType,
        IFormFile privateFile,
        string conditions,
        string specialNotes)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _doctorService.UpdateClinicalNotesAsync(new UpdateClinicalNotesRequest
        {
            AppointmentId = id,
            DoctorId = context.Doctor!.Id,
            UpdatedByUserId = context.User!.Id,
            DoctorDisplayName = $"Dr. {context.User.FirstName} {context.User.LastName}",
            Diagnosis = diagnosis ?? string.Empty,
            TreatmentPlan = treatmentPlan ?? string.Empty,
            ClinicalNotes = clinicalNotes ?? string.Empty,
            PrivateNotes = privateNotes ?? string.Empty,
            BloodType = bloodType,
            ChronicConditions = chronicConditions,
            Allergies = allergies,
            Conditions = conditions,
            SpecialNotes = specialNotes,
            MedicalFile = medicalFile,
            RecordTitle = recordTitle,
            RecordType = recordType,
            PrivateFile = privateFile
        });

        if (result.NotFound)
        {
            return NotFound();
        }

        TempData["Success"] = "Clinical notes and patient profile updated successfully!";
        return RedirectToAction(nameof(AppointmentDetails), new { id });
    }

    public async Task<IActionResult> Prescribe(int appointmentId)
    {
        var context = await RequireDoctorAsync(loginRedirect: true);
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var appointment = await _doctorService.GetPrescribeAppointmentAsync(context.Doctor!.Id, appointmentId);
        if (appointment == null)
        {
            TempData["Error"] = "Prescription requires a valid appointment. The specified appointment was not found.";
            return RedirectToAction(nameof(Dashboard));
        }

        return View(appointment);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePrescription(
        int appointmentId,
        string medicationName,
        string dosage,
        string frequency,
        string duration,
        int quantity,
        string instructions,
        bool isRefillable)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _doctorService.CreatePrescriptionAsync(new CreatePrescriptionRequest
        {
            AppointmentId = appointmentId,
            DoctorId = context.Doctor!.Id,
            MedicationName = medicationName,
            Dosage = dosage,
            Frequency = frequency,
            Duration = duration,
            Quantity = quantity,
            Instructions = instructions ?? string.Empty,
            IsRefillable = isRefillable
        });

        if (result.NotFound)
        {
            TempData["Error"] = "Prescription requires a valid appointment. The specified appointment was not found.";
            return RedirectToAction(nameof(Dashboard));
        }

        TempData["Success"] = "Prescription created successfully!";
        return RedirectToAction(nameof(AppointmentDetails), new { id = appointmentId });
    }

    [HttpPost]
    public async Task<IActionResult> RequestConsent(int referralId)
    {
        var result = await _doctorService.RequestReferralConsentAsync(referralId);
        if (result.NotFound)
        {
            return NotFound();
        }

        TempData["Success"] = $"Consent request sent to {result.PatientName}.";
        return RedirectToAction(nameof(MyReferrals));
    }

    public async Task<IActionResult> ReportRequests()
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var requests = await _doctorService.GetReportRequestsAsync(context.Doctor!.Id);
        return View(requests);
    }

    public async Task<IActionResult> GenerateReport(int id)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var viewModel = await _doctorService.BuildGenerateReportViewModelAsync(
            context.Doctor!.Id,
            id,
            $"Dr. {context.User!.FirstName} {context.User.LastName}");

        return viewModel == null ? NotFound() : View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateReport(int id, string reportContent, string summary)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _doctorService.ApproveReportRequestAsync(
            id,
            context.Doctor!.Id,
            context.User!.Id,
            reportContent,
            summary);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (result.Forbidden)
        {
            return Forbid();
        }

        TempData["Success"] = "Medical report generated and sent to patient!";
        return RedirectToAction(nameof(ReportRequests));
    }

    public async Task<IActionResult> RejectReportRequest(int id)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var viewModel = await _doctorService.GetRejectReportViewModelAsync(id, context.Doctor!.Id);
        return viewModel == null ? NotFound() : View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectReportRequest(int id, string rejectionReason)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _doctorService.RejectReportRequestAsync(
            id,
            context.Doctor!.Id,
            context.User!.Id,
            rejectionReason);
        if (result.NotFound)
        {
            return NotFound();
        }

        if (result.Forbidden)
        {
            return Forbid();
        }

        TempData["Success"] = "Report request rejected successfully.";
        return RedirectToAction(nameof(ReportRequests));
    }

    public async Task<IActionResult> CreateReferral(int patientId)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var viewModel = await _doctorService.BuildCreateReferralViewModelAsync(context.Doctor!.Id, patientId);
        return viewModel == null ? NotFound() : View(viewModel);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [Route("Doctor/CreateReferral")]
    public async Task<IActionResult> CreateReferral(CreateReferralViewModel model, bool requireConsent = false)
    {
        if (!ModelState.IsValid)
        {
            var context = await RequireDoctorAsync();
            if (context.Doctor != null)
            {
                model.Doctors = await _doctorService.GetReferralDoctorOptionsAsync(context.Doctor.Id);
            }

            return View(model);
        }

        try
        {
            var result = await _doctorService.CreateReferralAsync(new CreateReferralRequest
            {
                PatientId = model.PatientId,
                FromDoctorId = model.FromDoctorId,
                ToDoctorId = model.ToDoctorId,
                Reason = model.Reason,
                Notes = model.Notes,
                RequireConsent = requireConsent
            });

            TempData["Success"] = "Patient referred successfully!";
            return RedirectToAction(nameof(PatientHistory), new { patientId = result.PatientId });
        }
        catch (Exception ex)
        {
            TempData["Error"] = $"Error: {ex.Message}";
            return View(model);
        }
    }

    public async Task<IActionResult> MyReferrals()
    {
        var context = await RequireDoctorAsync(loginRedirect: true);
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var referrals = await _doctorService.GetIncomingReferralsAsync(context.Doctor!.Id);
        return View(referrals);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptReferral(int id)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _doctorService.AcceptReferralAsync(id, context.Doctor!.Id);
        if (result.NotFound)
        {
            return NotFound();
        }

        TempData["Success"] = "Referral accepted! You now have access to the patient's Level 2 data.";
        return RedirectToAction(nameof(MyReferrals));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectReferral(int id)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        var result = await _doctorService.RejectReferralAsync(id, context.Doctor!.Id);
        if (result.NotFound)
        {
            return NotFound();
        }

        TempData["Success"] = "Referral rejected.";
        return RedirectToAction(nameof(MyReferrals));
    }

    public async Task<IActionResult> MyPatients()
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        ViewBag.DoctorId = context.Doctor!.Id;
        var patients = await _doctorService.GetMyPatientsAsync(context.Doctor.Id);
        return View(patients);
    }

    public async Task<IActionResult> BookReferredAppointment(int patientId, int doctorId)
    {
        var context = await RequireDoctorAsync();
        if (context.ErrorResult != null)
        {
            return context.ErrorResult;
        }

        if (context.Doctor!.Id != doctorId)
        {
            return Unauthorized();
        }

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
        return RedirectToAction(nameof(MyReferrals));
    }

    private async Task<DoctorActionContext> RequireDoctorAsync(bool loginRedirect = false)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return new DoctorActionContext
            {
                ErrorResult = loginRedirect
                    ? RedirectToAction("Login", "Account")
                    : RedirectToAction("Index", "Home")
            };
        }

        var lookup = await _doctorService.GetDoctorContextAsync(user.Id);
        if (lookup.UserNotFound)
        {
            return new DoctorActionContext
            {
                ErrorResult = loginRedirect
                    ? RedirectToAction("Login", "Account")
                    : RedirectToAction("Index", "Home")
            };
        }

        if (lookup.DoctorNotFound)
        {
            return new DoctorActionContext
            {
                User = lookup.User,
                ErrorResult = RedirectToAction("Index", "Home")
            };
        }

        return new DoctorActionContext
        {
            User = lookup.User,
            Doctor = lookup.Doctor
        };
    }

    private sealed class DoctorActionContext
    {
        public ApplicationUser? User { get; init; }
        public Doctor? Doctor { get; init; }
        public IActionResult? ErrorResult { get; init; }
    }
}
