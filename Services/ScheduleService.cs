using medicalapp.Data;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.EntityFrameworkCore;

namespace medicalapp.Services;

public class ScheduleService : IScheduleService
{
    private readonly ApplicationDbContext _context;

    public ScheduleService(ApplicationDbContext context)
    {
        _context = context;
    }

    public async Task<List<Schedule>> GetDoctorSchedulesAsync(
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Schedules
            .Where(s => s.DoctorId == doctorId)
            .OrderBy(s => s.DayOfWeek)
            .ThenBy(s => s.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<AvailableSlotViewModel>> GetAvailableSlotsAsync(
        int doctorId,
        DateTime date,
        CancellationToken cancellationToken = default)
    {
        var day = date.Date;
        if (day < DateTime.Today)
        {
            return new List<AvailableSlotViewModel>();
        }

        await EnsureDefaultSchedulesAsync(doctorId, cancellationToken);

        var schedules = await _context.Schedules
            .Where(s => s.DoctorId == doctorId
                && s.IsAvailable
                && s.DayOfWeek == day.DayOfWeek
                && (s.StartDate == null || s.StartDate.Value.Date <= day)
                && (s.EndDate == null || s.EndDate.Value.Date >= day))
            .ToListAsync(cancellationToken);

        if (schedules.Count == 0)
        {
            return new List<AvailableSlotViewModel>();
        }

        var appointments = await _context.Appointments
            .Where(a => a.DoctorId == doctorId
                && a.AppointmentDate.Date == day
                && a.Status != "Cancelled")
            .ToListAsync(cancellationToken);

        var maxPerDay = schedules.Max(s => s.MaxPatientsPerDay);
        if (appointments.Count >= maxPerDay)
        {
            return new List<AvailableSlotViewModel>();
        }

        var slots = new List<AvailableSlotViewModel>();
        var now = DateTime.Now;

        foreach (var schedule in schedules)
        {
            var durationMinutes = schedule.SlotDuration > 0 ? schedule.SlotDuration : 30;
            var slotDuration = TimeSpan.FromMinutes(durationMinutes);
            var current = schedule.StartTime;

            while (current + slotDuration <= schedule.EndTime)
            {
                var slotStart = day.Add(current);
                if (slotStart > now && !HasOverlap(appointments, current, current.Add(slotDuration)))
                {
                    slots.Add(new AvailableSlotViewModel
                    {
                        Start = slotStart,
                        Label = slotStart.ToString("hh:mm tt"),
                        Value = slotStart.ToString("yyyy-MM-ddTHH:mm")
                    });
                }

                current = current.Add(slotDuration);
            }
        }

        return slots
            .GroupBy(s => s.Start)
            .Select(g => g.First())
            .OrderBy(s => s.Start)
            .ToList();
    }

    public async Task<SlotValidationResult> ValidateSlotAsync(
        int doctorId,
        DateTime appointmentDateTime,
        int durationMinutes = 30,
        int excludeAppointmentId = 0,
        CancellationToken cancellationToken = default)
    {
        if (appointmentDateTime < DateTime.Now)
        {
            return SlotValidationResult.Invalid("Cannot book an appointment in the past.");
        }

        var slots = await GetAvailableSlotsAsync(doctorId, appointmentDateTime.Date, cancellationToken);
        if (slots.Count == 0)
        {
            return SlotValidationResult.Invalid("The doctor has no available slots on this date.");
        }

        var startTime = appointmentDateTime.TimeOfDay;
        var endTime = startTime.Add(TimeSpan.FromMinutes(durationMinutes));
        var matchesSchedule = await MatchesScheduleWindowAsync(
            doctorId,
            appointmentDateTime.Date,
            startTime,
            endTime,
            cancellationToken);

        if (!matchesSchedule)
        {
            return SlotValidationResult.Invalid("The selected time is outside the doctor's clinic hours.");
        }

        var hasConflict = await _context.Appointments.AnyAsync(
            a => a.DoctorId == doctorId
                && a.Id != excludeAppointmentId
                && a.AppointmentDate.Date == appointmentDateTime.Date
                && a.Status != "Cancelled"
                && ((startTime >= a.StartTime && startTime < a.EndTime)
                    || (endTime > a.StartTime && endTime <= a.EndTime)
                    || (startTime <= a.StartTime && endTime >= a.EndTime)),
            cancellationToken);

        if (hasConflict)
        {
            return SlotValidationResult.Invalid("The selected time slot is already booked.");
        }

        var slotExists = slots.Any(s => Math.Abs((s.Start - appointmentDateTime).TotalMinutes) < 1);
        if (!slotExists)
        {
            return SlotValidationResult.Invalid("The selected time slot is not available.");
        }

        return SlotValidationResult.Valid();
    }

    public async Task<ScheduleMutationResult> SetScheduleAvailabilityAsync(
        int scheduleId,
        int doctorId,
        bool isAvailable,
        CancellationToken cancellationToken = default)
    {
        var schedule = await _context.Schedules.FindAsync([scheduleId], cancellationToken);
        if (schedule == null)
        {
            return ScheduleMutationResult.NotFoundResult();
        }

        if (schedule.DoctorId != doctorId)
        {
            return ScheduleMutationResult.ForbiddenResult();
        }

        schedule.IsAvailable = isAvailable;
        await _context.SaveChangesAsync(cancellationToken);
        return ScheduleMutationResult.Succeeded();
    }

    public async Task<DoctorScheduleFormViewModel?> GetScheduleForEditAsync(
        int scheduleId,
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        var schedule = await _context.Schedules
            .FirstOrDefaultAsync(s => s.Id == scheduleId && s.DoctorId == doctorId, cancellationToken);

        if (schedule == null)
        {
            return null;
        }

        return MapToFormViewModel(schedule);
    }

    public async Task<ScheduleMutationResult> SaveScheduleAsync(
        int doctorId,
        DoctorScheduleFormViewModel model,
        CancellationToken cancellationToken = default)
    {
        if (model.EndTime <= model.StartTime)
        {
            return ScheduleMutationResult.Failed("End time must be after start time.");
        }

        if (model.StartDate.HasValue && model.EndDate.HasValue && model.StartDate.Value.Date > model.EndDate.Value.Date)
        {
            return ScheduleMutationResult.Failed("Effective end date must be on or after the start date.");
        }

        var startTime = model.StartTime.ToTimeSpan();
        var endTime = model.EndTime.ToTimeSpan();
        var excludeId = model.Id ?? 0;

        var overlaps = await _context.Schedules.AnyAsync(
            s => s.DoctorId == doctorId
                && s.DayOfWeek == model.DayOfWeek
                && s.Id != excludeId
                && startTime < s.EndTime
                && endTime > s.StartTime,
            cancellationToken);

        if (overlaps)
        {
            return ScheduleMutationResult.Failed("This time block overlaps with an existing block on the same day.");
        }

        Schedule schedule;
        if (model.Id.HasValue)
        {
            schedule = await _context.Schedules.FindAsync([model.Id.Value], cancellationToken);
            if (schedule == null)
            {
                return ScheduleMutationResult.NotFoundResult();
            }

            if (schedule.DoctorId != doctorId)
            {
                return ScheduleMutationResult.ForbiddenResult();
            }
        }
        else
        {
            schedule = new Schedule { DoctorId = doctorId };
            _context.Schedules.Add(schedule);
        }

        schedule.DayOfWeek = model.DayOfWeek;
        schedule.StartTime = startTime;
        schedule.EndTime = endTime;
        schedule.SlotDuration = model.SlotDuration;
        schedule.MaxPatientsPerDay = model.MaxPatientsPerDay;
        schedule.IsAvailable = model.IsAvailable;
        schedule.StartDate = model.StartDate?.Date;
        schedule.EndDate = model.EndDate?.Date;

        await _context.SaveChangesAsync(cancellationToken);
        return ScheduleMutationResult.Succeeded();
    }

    public async Task<ScheduleMutationResult> DeleteScheduleAsync(
        int scheduleId,
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        var schedule = await _context.Schedules.FindAsync([scheduleId], cancellationToken);
        if (schedule == null)
        {
            return ScheduleMutationResult.NotFoundResult();
        }

        if (schedule.DoctorId != doctorId)
        {
            return ScheduleMutationResult.ForbiddenResult();
        }

        _context.Schedules.Remove(schedule);
        await _context.SaveChangesAsync(cancellationToken);
        return ScheduleMutationResult.Succeeded();
    }

    public async Task EnsureDefaultSchedulesAsync(int doctorId, CancellationToken cancellationToken = default)
    {
        var exists = await _context.Schedules.AnyAsync(s => s.DoctorId == doctorId, cancellationToken);
        if (exists)
        {
            return;
        }

        _context.Schedules.AddRange(CreateDefaultSchedules(doctorId));
        await _context.SaveChangesAsync(cancellationToken);
    }

    public static List<Schedule> CreateDefaultSchedules(int doctorId)
    {
        var weekdays = new[]
        {
            DayOfWeek.Monday,
            DayOfWeek.Tuesday,
            DayOfWeek.Wednesday,
            DayOfWeek.Thursday,
            DayOfWeek.Friday
        };

        var schedules = new List<Schedule>();
        foreach (var day in weekdays)
        {
            schedules.Add(new Schedule
            {
                DoctorId = doctorId,
                DayOfWeek = day,
                StartTime = new TimeSpan(9, 0, 0),
                EndTime = new TimeSpan(12, 0, 0),
                SlotDuration = 30,
                MaxPatientsPerDay = 12,
                IsAvailable = true
            });
            schedules.Add(new Schedule
            {
                DoctorId = doctorId,
                DayOfWeek = day,
                StartTime = new TimeSpan(14, 0, 0),
                EndTime = new TimeSpan(17, 0, 0),
                SlotDuration = 30,
                MaxPatientsPerDay = 12,
                IsAvailable = true
            });
        }

        return schedules;
    }

    private async Task<bool> MatchesScheduleWindowAsync(
        int doctorId,
        DateTime day,
        TimeSpan startTime,
        TimeSpan endTime,
        CancellationToken cancellationToken)
    {
        var schedules = await _context.Schedules
            .Where(s => s.DoctorId == doctorId
                && s.IsAvailable
                && s.DayOfWeek == day.DayOfWeek
                && (s.StartDate == null || s.StartDate.Value.Date <= day)
                && (s.EndDate == null || s.EndDate.Value.Date >= day))
            .ToListAsync(cancellationToken);

        return schedules.Any(s => startTime >= s.StartTime && endTime <= s.EndTime);
    }

    private static bool HasOverlap(IEnumerable<Appointment> appointments, TimeSpan start, TimeSpan end)
    {
        return appointments.Any(a =>
            (start >= a.StartTime && start < a.EndTime)
            || (end > a.StartTime && end <= a.EndTime)
            || (start <= a.StartTime && end >= a.EndTime));
    }

    private static DoctorScheduleFormViewModel MapToFormViewModel(Schedule schedule) =>
        new()
        {
            Id = schedule.Id,
            DayOfWeek = schedule.DayOfWeek,
            StartTime = TimeOnly.FromTimeSpan(schedule.StartTime),
            EndTime = TimeOnly.FromTimeSpan(schedule.EndTime),
            SlotDuration = schedule.SlotDuration,
            MaxPatientsPerDay = schedule.MaxPatientsPerDay,
            IsAvailable = schedule.IsAvailable,
            StartDate = schedule.StartDate,
            EndDate = schedule.EndDate
        };
}
