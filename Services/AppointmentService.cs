using medicalapp.Data;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace medicalapp.Services;

public class AppointmentService : IAppointmentService
{
    private const decimal DefaultTaxRate = 0.06m;
    private readonly ApplicationDbContext _context;
    private readonly IInvoiceService _invoiceService;
    private readonly IScheduleService _scheduleService;

    public AppointmentService(
        ApplicationDbContext context,
        IInvoiceService invoiceService,
        IScheduleService scheduleService)
    {
        _context = context;
        _invoiceService = invoiceService;
        _scheduleService = scheduleService;
    }

    public (decimal TaxAmount, decimal TotalAmount) CalculateFees(decimal consultationFee, decimal taxRate = DefaultTaxRate)
    {
        var taxAmount = consultationFee * taxRate;
        var totalAmount = consultationFee + taxAmount;
        return (taxAmount, totalAmount);
    }

    public async Task<bool> HasSlotConflictAsync(
        int doctorId,
        int excludeAppointmentId,
        DateTime appointmentDate,
        TimeSpan startTime,
        TimeSpan endTime,
        CancellationToken cancellationToken = default)
    {
        return await _context.Appointments.AnyAsync(
            a => a.DoctorId == doctorId
                && a.Id != excludeAppointmentId
                && a.AppointmentDate.Date == appointmentDate.Date
                && a.Status != "Cancelled"
                && ((startTime >= a.StartTime && startTime < a.EndTime)
                    || (endTime > a.StartTime && endTime <= a.EndTime)
                    || (startTime <= a.StartTime && endTime >= a.EndTime)),
            cancellationToken);
    }

    public async Task<BookAppointmentResult> BookAsync(BookAppointmentRequest request, CancellationToken cancellationToken = default)
    {
        var doctor = await _context.Doctors
            .AsNoTracking()
            .FirstOrDefaultAsync(d => d.Id == request.DoctorId, cancellationToken);

        if (doctor == null)
        {
            return BookAppointmentResult.DoctorNotFoundResult();
        }

        var validation = await _scheduleService.ValidateSlotAsync(
            request.DoctorId,
            request.AppointmentDate,
            request.DurationMinutes,
            cancellationToken: cancellationToken);

        if (!validation.IsValid)
        {
            return BookAppointmentResult.InvalidSlotResult(
                validation.ErrorMessage ?? "The selected time slot is not available.");
        }

        var startTime = request.AppointmentDate.TimeOfDay;
        var endTime = startTime.Add(TimeSpan.FromMinutes(request.DurationMinutes));
        var (taxAmount, totalAmount) = CalculateFees(doctor.ConsultationFee);

        var appointment = new Appointment
        {
            PatientId = request.PatientId,
            DoctorId = request.DoctorId,
            AppointmentDate = request.AppointmentDate,
            StartTime = startTime,
            EndTime = endTime,
            Status = "Pending",
            Type = request.Type,
            ReasonForVisit = request.ReasonForVisit,
            Symptoms = request.Symptoms,
            DoctorNotes = string.Empty,
            ConsultationFee = doctor.ConsultationFee,
            TaxAmount = taxAmount,
            TotalAmount = totalAmount,
            IsPaid = false,
            PaymentMethod = string.Empty,
            PaymentReference = string.Empty,
            CreatedAt = DateTime.Now,
            CreatedBy = request.CreatedBy,
            UpdatedBy = string.Empty
        };

        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync(cancellationToken);

        return BookAppointmentResult.Succeeded(appointment);
    }

    public async Task<RescheduleResult> RescheduleAsync(
        RescheduleAppointmentRequest request,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == request.AppointmentId, cancellationToken);

        if (appointment == null)
        {
            return RescheduleResult.AppointmentNotFound();
        }

        if (request.Audience == RescheduleAudience.Patient
            && request.PatientId.HasValue
            && appointment.PatientId != request.PatientId.Value)
        {
            return RescheduleResult.AppointmentNotFound();
        }

        var canReschedule = request.Audience == RescheduleAudience.Patient
            ? CanPatientReschedule(appointment.Status)
            : CanStaffReschedule(appointment.Status);

        if (!canReschedule)
        {
            return RescheduleResult.StatusNotAllowed();
        }

        var newDateTime = request.NewAppointmentDate.Date.Add(request.NewStartTime);
        var durationMinutes = (int)Math.Max(1, (request.NewEndTime - request.NewStartTime).TotalMinutes);
        var validation = await _scheduleService.ValidateSlotAsync(
            appointment.DoctorId,
            newDateTime,
            durationMinutes,
            appointment.Id,
            cancellationToken);

        if (!validation.IsValid)
        {
            return RescheduleResult.Conflict();
        }

        appointment.AppointmentDate = request.NewAppointmentDate;
        appointment.StartTime = request.NewStartTime;
        appointment.EndTime = request.NewEndTime;
        appointment.UpdatedAt = DateTime.Now;
        appointment.UpdatedBy = request.UpdatedBy;
        appointment.Status = "Pending";

        await _context.SaveChangesAsync(cancellationToken);

        return RescheduleResult.Succeeded();
    }

    public bool CanPatientReschedule(string status) =>
        status is "Pending" or "Confirmed";

    public bool CanStaffReschedule(string status) => CanCancel(status);

    public bool CanCancel(string status) =>
        status is not "Completed" and not "Cancelled";

    public async Task<DoctorAppointmentResult> ConfirmByDoctorAsync(
        int appointmentId,
        int doctorId,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId, cancellationToken);

        if (appointment == null)
        {
            return DoctorAppointmentResult.AppointmentNotFound();
        }

        appointment.Status = "Confirmed";
        appointment.UpdatedAt = DateTime.Now;
        appointment.UpdatedBy = updatedBy;

        await _context.SaveChangesAsync(cancellationToken);
        return DoctorAppointmentResult.Succeeded();
    }

    public async Task<DoctorAppointmentResult> RejectByDoctorAsync(
        int appointmentId,
        int doctorId,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId, cancellationToken);

        if (appointment == null)
        {
            return DoctorAppointmentResult.AppointmentNotFound();
        }

        appointment.Status = "Cancelled";
        appointment.UpdatedAt = DateTime.Now;
        appointment.UpdatedBy = updatedBy;

        await _context.SaveChangesAsync(cancellationToken);
        return DoctorAppointmentResult.Succeeded();
    }

    public async Task<DoctorAppointmentResult> CompleteByDoctorAsync(
        int appointmentId,
        int doctorId,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId, cancellationToken);

        if (appointment == null)
        {
            return DoctorAppointmentResult.AppointmentNotFound();
        }

        await CompleteAppointmentAsync(appointment, updatedBy, cancellationToken);
        return DoctorAppointmentResult.Succeeded();
    }

    public async Task<Appointment?> GetForDoctorAsync(
        int appointmentId,
        int doctorId,
        bool includePrescriptions = false,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Appointments
            .Include(a => a.Patient)
                .ThenInclude(p => p.User)
            .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
            .AsQueryable();

        if (includePrescriptions)
        {
            query = query.Include(a => a.Prescriptions);
        }

        return await query.FirstOrDefaultAsync(
            a => a.Id == appointmentId && a.DoctorId == doctorId,
            cancellationToken);
    }

    public async Task<List<Appointment>> ListForDoctorAsync(
        int doctorId,
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Appointments
            .Include(a => a.Patient)
                .ThenInclude(p => p.User)
            .Where(a => a.DoctorId == doctorId);

        if (!string.IsNullOrEmpty(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.ToLower();
            query = query.Where(a => a.Status.ToLower() == normalizedStatus);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDate)
            .ThenBy(a => a.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<ReceptionistBookAppointmentViewModel?> BuildReferredBookingViewModelAsync(
        int patientId,
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == patientId, cancellationToken);

        var doctor = await _context.Doctors
            .Include(d => d.User)
            .FirstOrDefaultAsync(d => d.Id == doctorId, cancellationToken);

        if (patient == null || doctor == null)
        {
            return null;
        }

        return new ReceptionistBookAppointmentViewModel
        {
            PatientId = patientId,
            DoctorId = doctorId,
            PatientName = $"{patient.User.FirstName} {patient.User.LastName}",
            DoctorName = $"Dr. {doctor.User.FirstName} {doctor.User.LastName}",
            AppointmentDate = DateTime.Now.AddDays(1),
            ReasonForVisit = "Referred by another doctor"
        };
    }

    public async Task PopulateReferredBookingNamesAsync(
        ReceptionistBookAppointmentViewModel model,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == model.PatientId, cancellationToken);

        var doctor = await _context.Doctors
            .Include(d => d.User)
            .FirstOrDefaultAsync(d => d.Id == model.DoctorId, cancellationToken);

        if (patient != null)
        {
            model.PatientName = $"{patient.User.FirstName} {patient.User.LastName}";
        }

        if (doctor != null)
        {
            model.DoctorName = $"Dr. {doctor.User.FirstName} {doctor.User.LastName}";
        }
    }

    public async Task<ReceptionistDashboardData> GetReceptionistDashboardAsync(
        CancellationToken cancellationToken = default)
    {
        var today = DateTime.Today;

        var todayAppointments = await _context.Appointments
            .Include(a => a.Patient)
                .ThenInclude(p => p.User)
            .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
            .Where(a => a.AppointmentDate.Date == today)
            .OrderBy(a => a.AppointmentDate)
            .ThenBy(a => a.StartTime)
            .ToListAsync(cancellationToken);

        var pendingCount = await _context.Appointments
            .CountAsync(a => a.Status == "Pending", cancellationToken);

        var activeTodayCount = todayAppointments
            .Count(a => a.Status is "Confirmed" or "InProgress");

        return new ReceptionistDashboardData
        {
            ViewModel = new ReceptionistDashboardViewModel
            {
                TodayAppointments = todayAppointments,
                PendingCount = pendingCount,
                TodayCount = todayAppointments.Count,
                ActiveTodayCount = activeTodayCount
            }
        };
    }

    public async Task<List<Appointment>> ListAllAsync(
        string? status = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Appointments
            .Include(a => a.Patient)
                .ThenInclude(p => p.User)
            .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
            .Include(a => a.Invoice)
            .AsQueryable();

        if (!string.IsNullOrEmpty(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
        {
            var normalizedStatus = status.ToLower();
            query = query.Where(a => a.Status.ToLower() == normalizedStatus);
        }

        return await query
            .OrderByDescending(a => a.AppointmentDate)
            .ThenBy(a => a.StartTime)
            .ToListAsync(cancellationToken);
    }

    public async Task<Appointment?> GetDetailsAsync(
        int appointmentId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Appointments
            .Include(a => a.Patient)
                .ThenInclude(p => p.User)
            .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);
    }

    public async Task<StaffAppointmentResult> CheckInAsync(
        int appointmentId,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (appointment == null)
        {
            return StaffAppointmentResult.AppointmentNotFound();
        }

        appointment.Status = "InProgress";
        appointment.UpdatedAt = DateTime.Now;
        appointment.UpdatedBy = updatedBy;

        await _context.SaveChangesAsync(cancellationToken);
        return StaffAppointmentResult.Succeeded();
    }

    public async Task<StaffAppointmentResult> CheckOutAsync(
        int appointmentId,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (appointment == null)
        {
            return StaffAppointmentResult.AppointmentNotFound();
        }

        if (!CanStaffReschedule(appointment.Status))
        {
            return StaffAppointmentResult.StatusNotAllowed();
        }

        await CompleteAppointmentAsync(appointment, updatedBy, cancellationToken);
        return StaffAppointmentResult.Succeeded();
    }

    public async Task<StaffAppointmentResult> CancelByStaffAsync(
        int appointmentId,
        string? cancellationReason,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointmentId, cancellationToken);

        if (appointment == null)
        {
            return StaffAppointmentResult.AppointmentNotFound();
        }

        if (!CanCancel(appointment.Status))
        {
            return StaffAppointmentResult.StatusNotAllowed();
        }

        appointment.Status = "Cancelled";
        appointment.UpdatedAt = DateTime.Now;
        appointment.UpdatedBy = updatedBy;
        appointment.DoctorNotes = $"Cancelled by receptionist. Reason: {cancellationReason ?? "Not specified"}";

        await _context.SaveChangesAsync(cancellationToken);
        return StaffAppointmentResult.Succeeded();
    }

    public async Task<StaffAppointmentResult> CancelByPatientAsync(
        int appointmentId,
        int patientId,
        string updatedBy,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointmentId && a.PatientId == patientId, cancellationToken);

        if (appointment == null)
        {
            return StaffAppointmentResult.AppointmentNotFound();
        }

        if (!CanCancel(appointment.Status))
        {
            return StaffAppointmentResult.StatusNotAllowed();
        }

        appointment.Status = "Cancelled";
        appointment.UpdatedAt = DateTime.Now;
        appointment.UpdatedBy = updatedBy;

        await _context.SaveChangesAsync(cancellationToken);
        return StaffAppointmentResult.Succeeded();
    }

    public async Task<BookAppointmentViewModel> BuildPatientBookingFormAsync(
        int? preselectedDoctorId = null,
        CancellationToken cancellationToken = default)
    {
        var doctors = await GetDoctorSelectListAsync(cancellationToken);
        var viewModel = new BookAppointmentViewModel
        {
            Doctors = doctors
        };

        if (preselectedDoctorId.HasValue
            && doctors.Any(d => d.Value == preselectedDoctorId.Value.ToString()))
        {
            viewModel.DoctorId = preselectedDoctorId.Value;
        }

        return viewModel;
    }

    public async Task PopulatePatientBookingFormAsync(
        BookAppointmentViewModel model,
        CancellationToken cancellationToken = default)
    {
        model.Doctors = await GetDoctorSelectListAsync(cancellationToken);
    }

    public async Task<List<Appointment>> ListForPatientAsync(
        int patientId,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .Include(p => p.Appointments)
                .ThenInclude(a => a.Doctor)
                .ThenInclude(d => d.User)
            .FirstOrDefaultAsync(p => p.Id == patientId, cancellationToken);

        return patient?.Appointments?.ToList() ?? new List<Appointment>();
    }

    public async Task<Appointment?> GetForPatientAsync(
        int appointmentId,
        int patientId,
        bool includePrescriptions = false,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Appointments
            .Include(a => a.Patient)
                .ThenInclude(p => p.User)
            .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
            .AsQueryable();

        if (includePrescriptions)
        {
            query = query.Include(a => a.Prescriptions);
        }

        return await query.FirstOrDefaultAsync(
            a => a.Id == appointmentId && a.PatientId == patientId,
            cancellationToken);
    }

    public async Task<ReceptionistBookAppointmentViewModel> BuildBookingFormAsync(
        CancellationToken cancellationToken = default)
    {
        return new ReceptionistBookAppointmentViewModel
        {
            Patients = await GetPatientSelectListAsync(cancellationToken),
            Doctors = await GetDoctorSelectListAsync(cancellationToken)
        };
    }

    public async Task PopulateBookingFormAsync(
        ReceptionistBookAppointmentViewModel model,
        CancellationToken cancellationToken = default)
    {
        model.Patients = await GetPatientSelectListAsync(cancellationToken);
        model.Doctors = await GetDoctorSelectListAsync(cancellationToken);
    }

    public async Task<RescheduleFormResult> BuildRescheduleViewModelForPatientAsync(
        int appointmentId,
        int patientId,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
            .Include(a => a.Patient)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(a => a.Id == appointmentId && a.PatientId == patientId, cancellationToken);

        if (appointment == null)
        {
            return RescheduleFormResult.AppointmentNotFound();
        }

        if (!CanPatientReschedule(appointment.Status))
        {
            return RescheduleFormResult.StatusNotAllowed();
        }

        return RescheduleFormResult.Ready(MapRescheduleViewModel(appointment));
    }

    public async Task<RescheduleAppointmentViewModel?> BuildRescheduleViewModelAsync(
        int appointmentId,
        CancellationToken cancellationToken = default)
    {
        var appointment = await GetDetailsAsync(appointmentId, cancellationToken);
        if (appointment == null || !CanStaffReschedule(appointment.Status))
        {
            return null;
        }

        return MapRescheduleViewModel(appointment);
    }

    public async Task PopulateRescheduleDisplayAsync(
        RescheduleAppointmentViewModel model,
        CancellationToken cancellationToken = default)
    {
        var appointment = await GetDetailsAsync(model.AppointmentId, cancellationToken);
        if (appointment == null)
        {
            return;
        }

        model.PatientName = $"{appointment.Patient.User.FirstName} {appointment.Patient.User.LastName}";
        model.DoctorName = $"Dr. {appointment.Doctor.User.FirstName} {appointment.Doctor.User.LastName}";
        model.CurrentDate = appointment.AppointmentDate;
        model.CurrentStartTime = TimeOnly.FromTimeSpan(appointment.StartTime);
        model.CurrentEndTime = TimeOnly.FromTimeSpan(appointment.EndTime);
    }

    private async Task CompleteAppointmentAsync(
        Appointment appointment,
        string updatedBy,
        CancellationToken cancellationToken)
    {
        appointment.Status = "Completed";
        appointment.UpdatedAt = DateTime.Now;
        appointment.UpdatedBy = updatedBy;

        await _invoiceService.GenerateForAppointmentAsync(new GenerateInvoiceRequest
        {
            AppointmentId = appointment.Id,
            CreatedBy = updatedBy
        }, cancellationToken);

        await _context.SaveChangesAsync(cancellationToken);
    }

    private async Task<List<SelectListItem>> GetPatientSelectListAsync(CancellationToken cancellationToken)
    {
        return await _context.Patients
            .Include(p => p.User)
            .Select(p => new SelectListItem
            {
                Value = p.Id.ToString(),
                Text = $"{p.User.FirstName} {p.User.LastName} ({p.User.Email})"
            })
            .ToListAsync(cancellationToken);
    }

    private async Task<List<SelectListItem>> GetDoctorSelectListAsync(CancellationToken cancellationToken)
    {
        return await _context.Doctors
            .Include(d => d.User)
            .Where(d => d.IsVerified)
            .Select(d => new SelectListItem
            {
                Value = d.Id.ToString(),
                Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization}"
            })
            .ToListAsync(cancellationToken);
    }

    private static RescheduleAppointmentViewModel MapRescheduleViewModel(Appointment appointment)
    {
        return new RescheduleAppointmentViewModel
        {
            AppointmentId = appointment.Id,
            PatientName = $"{appointment.Patient.User.FirstName} {appointment.Patient.User.LastName}",
            DoctorName = $"Dr. {appointment.Doctor.User.FirstName} {appointment.Doctor.User.LastName}",
            CurrentDate = appointment.AppointmentDate,
            CurrentStartTime = TimeOnly.FromTimeSpan(appointment.StartTime),
            CurrentEndTime = TimeOnly.FromTimeSpan(appointment.EndTime),
            NewAppointmentDate = appointment.AppointmentDate,
            NewStartTime = TimeOnly.FromTimeSpan(appointment.StartTime),
            NewEndTime = TimeOnly.FromTimeSpan(appointment.EndTime)
        };
    }
}
