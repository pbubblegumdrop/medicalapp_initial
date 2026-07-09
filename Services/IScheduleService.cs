using medicalapp.Models;
using medicalapp.Models.ViewModels;

namespace medicalapp.Services;

public interface IScheduleService
{
    Task<List<Schedule>> GetDoctorSchedulesAsync(int doctorId, CancellationToken cancellationToken = default);

    Task<List<AvailableSlotViewModel>> GetAvailableSlotsAsync(
        int doctorId,
        DateTime date,
        CancellationToken cancellationToken = default);

    Task<SlotValidationResult> ValidateSlotAsync(
        int doctorId,
        DateTime appointmentDateTime,
        int durationMinutes = 30,
        int excludeAppointmentId = 0,
        CancellationToken cancellationToken = default);

    Task<ScheduleMutationResult> SetScheduleAvailabilityAsync(
        int scheduleId,
        int doctorId,
        bool isAvailable,
        CancellationToken cancellationToken = default);

    Task<DoctorScheduleFormViewModel?> GetScheduleForEditAsync(
        int scheduleId,
        int doctorId,
        CancellationToken cancellationToken = default);

    Task<ScheduleMutationResult> SaveScheduleAsync(
        int doctorId,
        DoctorScheduleFormViewModel model,
        CancellationToken cancellationToken = default);

    Task<ScheduleMutationResult> DeleteScheduleAsync(
        int scheduleId,
        int doctorId,
        CancellationToken cancellationToken = default);

    Task EnsureDefaultSchedulesAsync(int doctorId, CancellationToken cancellationToken = default);
}

public sealed class SlotValidationResult
{
    public bool IsValid { get; init; }
    public string? ErrorMessage { get; init; }

    public static SlotValidationResult Valid() => new() { IsValid = true };

    public static SlotValidationResult Invalid(string message) =>
        new() { IsValid = false, ErrorMessage = message };
}

public sealed class ScheduleMutationResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }
    public bool Forbidden { get; init; }
    public string? ErrorMessage { get; init; }

    public static ScheduleMutationResult Succeeded() => new() { Success = true };

    public static ScheduleMutationResult NotFoundResult() => new() { NotFound = true };

    public static ScheduleMutationResult ForbiddenResult() => new() { Forbidden = true };

    public static ScheduleMutationResult Failed(string message) =>
        new() { ErrorMessage = message };
}
