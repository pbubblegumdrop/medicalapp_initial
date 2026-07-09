using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace medicalapp.Services;

public interface IAppointmentService
{
    (decimal TaxAmount, decimal TotalAmount) CalculateFees(decimal consultationFee, decimal taxRate = 0.06m);

    Task<bool> HasSlotConflictAsync(
        int doctorId,
        int excludeAppointmentId,
        DateTime appointmentDate,
        TimeSpan startTime,
        TimeSpan endTime,
        CancellationToken cancellationToken = default);

    Task<BookAppointmentResult> BookAsync(BookAppointmentRequest request, CancellationToken cancellationToken = default);

    Task<RescheduleResult> RescheduleAsync(
        RescheduleAppointmentRequest request,
        CancellationToken cancellationToken = default);

    bool CanPatientReschedule(string status);

    bool CanStaffReschedule(string status);

    bool CanCancel(string status);

    Task<DoctorAppointmentResult> ConfirmByDoctorAsync(
        int appointmentId,
        int doctorId,
        string updatedBy,
        CancellationToken cancellationToken = default);

    Task<DoctorAppointmentResult> RejectByDoctorAsync(
        int appointmentId,
        int doctorId,
        string updatedBy,
        CancellationToken cancellationToken = default);

    Task<DoctorAppointmentResult> CompleteByDoctorAsync(
        int appointmentId,
        int doctorId,
        string updatedBy,
        CancellationToken cancellationToken = default);

    Task<Appointment?> GetForDoctorAsync(
        int appointmentId,
        int doctorId,
        bool includePrescriptions = false,
        CancellationToken cancellationToken = default);

    Task<List<Appointment>> ListForDoctorAsync(
        int doctorId,
        string? status = null,
        CancellationToken cancellationToken = default);

    Task<ReceptionistBookAppointmentViewModel?> BuildReferredBookingViewModelAsync(
        int patientId,
        int doctorId,
        CancellationToken cancellationToken = default);

    Task PopulateReferredBookingNamesAsync(
        ReceptionistBookAppointmentViewModel model,
        CancellationToken cancellationToken = default);

    Task<ReceptionistDashboardData> GetReceptionistDashboardAsync(CancellationToken cancellationToken = default);

    Task<List<Appointment>> ListAllAsync(string? status = null, CancellationToken cancellationToken = default);

    Task<Appointment?> GetDetailsAsync(int appointmentId, CancellationToken cancellationToken = default);

    Task<StaffAppointmentResult> CheckInAsync(
        int appointmentId,
        string updatedBy,
        CancellationToken cancellationToken = default);

    Task<StaffAppointmentResult> CheckOutAsync(
        int appointmentId,
        string updatedBy,
        CancellationToken cancellationToken = default);

    Task<StaffAppointmentResult> CancelByStaffAsync(
        int appointmentId,
        string? cancellationReason,
        string updatedBy,
        CancellationToken cancellationToken = default);

    Task<StaffAppointmentResult> CancelByPatientAsync(
        int appointmentId,
        int patientId,
        string updatedBy,
        CancellationToken cancellationToken = default);

    Task<BookAppointmentViewModel> BuildPatientBookingFormAsync(
        int? preselectedDoctorId = null,
        CancellationToken cancellationToken = default);

    Task PopulatePatientBookingFormAsync(
        BookAppointmentViewModel model,
        CancellationToken cancellationToken = default);

    Task<List<Appointment>> ListForPatientAsync(int patientId, CancellationToken cancellationToken = default);

    Task<Appointment?> GetForPatientAsync(
        int appointmentId,
        int patientId,
        bool includePrescriptions = false,
        CancellationToken cancellationToken = default);

    Task<RescheduleFormResult> BuildRescheduleViewModelForPatientAsync(
        int appointmentId,
        int patientId,
        CancellationToken cancellationToken = default);

    Task<ReceptionistBookAppointmentViewModel> BuildBookingFormAsync(CancellationToken cancellationToken = default);

    Task PopulateBookingFormAsync(
        ReceptionistBookAppointmentViewModel model,
        CancellationToken cancellationToken = default);

    Task<RescheduleAppointmentViewModel?> BuildRescheduleViewModelAsync(
        int appointmentId,
        CancellationToken cancellationToken = default);

    Task PopulateRescheduleDisplayAsync(
        RescheduleAppointmentViewModel model,
        CancellationToken cancellationToken = default);
}

public sealed class BookAppointmentResult
{
    public Appointment? Appointment { get; init; }
    public bool DoctorNotFound { get; init; }
    public bool InvalidSlot { get; init; }
    public string? ErrorMessage { get; init; }

    public bool Success => Appointment != null;

    public static BookAppointmentResult Succeeded(Appointment appointment) =>
        new() { Appointment = appointment };

    public static BookAppointmentResult DoctorNotFoundResult() =>
        new() { DoctorNotFound = true };

    public static BookAppointmentResult InvalidSlotResult(string message) =>
        new() { InvalidSlot = true, ErrorMessage = message };
}

public sealed class BookAppointmentRequest
{
    public int PatientId { get; init; }
    public int DoctorId { get; init; }
    public DateTime AppointmentDate { get; init; }
    public string Type { get; init; } = "In-Person";
    public string ReasonForVisit { get; init; } = string.Empty;
    public string Symptoms { get; init; } = string.Empty;
    public string CreatedBy { get; init; } = string.Empty;
    public int DurationMinutes { get; init; } = 30;
}

public enum RescheduleAudience
{
    Patient,
    Staff
}

public sealed class RescheduleAppointmentRequest
{
    public int AppointmentId { get; init; }
    public DateTime NewAppointmentDate { get; init; }
    public TimeSpan NewStartTime { get; init; }
    public TimeSpan NewEndTime { get; init; }
    public string UpdatedBy { get; init; } = string.Empty;
    public RescheduleAudience Audience { get; init; }
    public int? PatientId { get; init; }
}

public sealed class RescheduleResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }
    public bool InvalidStatus { get; init; }
    public bool SlotConflict { get; init; }

    public static RescheduleResult Succeeded() => new() { Success = true };

    public static RescheduleResult AppointmentNotFound() => new() { NotFound = true };

    public static RescheduleResult StatusNotAllowed() => new() { InvalidStatus = true };

    public static RescheduleResult Conflict() => new() { SlotConflict = true };
}

public sealed class DoctorAppointmentResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }

    public static DoctorAppointmentResult Succeeded() => new() { Success = true };

    public static DoctorAppointmentResult AppointmentNotFound() => new() { NotFound = true };
}

public sealed class StaffAppointmentResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }
    public bool InvalidStatus { get; init; }

    public static StaffAppointmentResult Succeeded() => new() { Success = true };

    public static StaffAppointmentResult AppointmentNotFound() => new() { NotFound = true };

    public static StaffAppointmentResult StatusNotAllowed() => new() { InvalidStatus = true };
}

public sealed class ReceptionistDashboardData
{
    public ReceptionistDashboardViewModel ViewModel { get; init; } = new();
}

public sealed class RescheduleFormResult
{
    public RescheduleAppointmentViewModel? ViewModel { get; init; }
    public bool NotFound { get; init; }
    public bool InvalidStatus { get; init; }

    public static RescheduleFormResult Ready(RescheduleAppointmentViewModel viewModel) =>
        new() { ViewModel = viewModel };

    public static RescheduleFormResult AppointmentNotFound() =>
        new() { NotFound = true };

    public static RescheduleFormResult StatusNotAllowed() =>
        new() { InvalidStatus = true };
}
