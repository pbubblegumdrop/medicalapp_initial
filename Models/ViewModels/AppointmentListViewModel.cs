using medicalapp.Models;

namespace medicalapp.Models.ViewModels;

public enum AppointmentListLayout
{
    Doctor,
    Receptionist,
    Patient,
    DoctorDashboard,
    DoctorPending,
    PatientDashboard,
    ReceptionistDashboard
}

public class AppointmentStatusFilterViewModel
{
    public string Mode { get; init; } = "server";
    public string? ActionName { get; init; }
    public string CurrentStatus { get; init; } = "all";
    public bool IncludeInProgress { get; init; } = true;
}

public class AppointmentListItemViewModel
{
    public int Id { get; set; }
    public DateTime AppointmentDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public string? PatientName { get; set; }
    public string? DoctorName { get; set; }
    public string? DoctorSpecialization { get; set; }
    public string? ReasonForVisit { get; set; }
    public bool HasInvoice { get; set; }
    public int? InvoiceId { get; set; }

    public static AppointmentListItemViewModel FromAppointment(Appointment appointment) =>
        new()
        {
            Id = appointment.Id,
            AppointmentDate = appointment.AppointmentDate,
            StartTime = appointment.StartTime,
            EndTime = appointment.EndTime,
            Status = appointment.Status,
            PatientName = FormatName(
                appointment.Patient?.User?.FirstName,
                appointment.Patient?.User?.LastName),
            DoctorName = FormatDoctorName(
                appointment.Doctor?.User?.FirstName,
                appointment.Doctor?.User?.LastName),
            DoctorSpecialization = appointment.Doctor?.Specialization,
            ReasonForVisit = appointment.ReasonForVisit,
            HasInvoice = appointment.Invoice != null,
            InvoiceId = appointment.Invoice?.Id
        };

    private static string FormatName(string? firstName, string? lastName) =>
        $"{firstName} {lastName}".Trim();

    private static string FormatDoctorName(string? firstName, string? lastName)
    {
        var name = FormatName(firstName, lastName);
        return string.IsNullOrEmpty(name) ? string.Empty : $"Dr. {name}";
    }
}
