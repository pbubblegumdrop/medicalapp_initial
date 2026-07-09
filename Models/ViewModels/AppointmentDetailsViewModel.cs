using medicalapp.Models;

namespace medicalapp.Models.ViewModels;

public enum AppointmentDetailsAudience
{
    Patient,
    Receptionist
}

public class AppointmentDetailsViewModel
{
    public int Id { get; set; }
    public int PatientId { get; set; }

    public string PatientName { get; set; } = string.Empty;
    public string DoctorName { get; set; } = string.Empty;
    public string? DoctorSpecialization { get; set; }

    public DateTime AppointmentDate { get; set; }
    public TimeSpan StartTime { get; set; }
    public TimeSpan EndTime { get; set; }
    public string Status { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public string ReasonForVisit { get; set; } = string.Empty;
    public string? Symptoms { get; set; }

    public string? Diagnosis { get; set; }
    public string? TreatmentPlan { get; set; }
    public string? ClinicalNotes { get; set; }

    public List<PrescriptionItemViewModel> Prescriptions { get; set; } = new();

    public bool ShowDoctorSection { get; set; }
    public bool ShowPatientSection { get; set; }
    public bool ShowClinicalSummary { get; set; }
    public bool CanReschedule { get; set; }
    public bool CanCancel { get; set; }
    public string BackAction { get; set; } = "Appointments";
    public string BackLabel { get; set; } = "Back to Appointments";

    public static AppointmentDetailsViewModel FromAppointment(
        Appointment appointment,
        AppointmentDetailsAudience audience,
        Func<string, bool> canCancel)
    {
        var patientName = FormatName(
            appointment.Patient?.User?.FirstName,
            appointment.Patient?.User?.LastName);

        var doctorName = FormatDoctorName(
            appointment.Doctor?.User?.FirstName,
            appointment.Doctor?.User?.LastName);

        var hasClinicalSummary =
            !string.IsNullOrEmpty(appointment.Diagnosis) ||
            !string.IsNullOrEmpty(appointment.TreatmentPlan) ||
            !string.IsNullOrEmpty(appointment.ClinicalNotes);

        var cancellable = canCancel(appointment.Status);
        var isStaffView = audience == AppointmentDetailsAudience.Receptionist;

        return new AppointmentDetailsViewModel
        {
            Id = appointment.Id,
            PatientId = appointment.PatientId,
            PatientName = patientName,
            DoctorName = doctorName,
            DoctorSpecialization = appointment.Doctor?.Specialization,
            AppointmentDate = appointment.AppointmentDate,
            StartTime = appointment.StartTime,
            EndTime = appointment.EndTime,
            Status = appointment.Status,
            Type = appointment.Type,
            ReasonForVisit = appointment.ReasonForVisit,
            Symptoms = appointment.Symptoms,
            Diagnosis = appointment.Diagnosis,
            TreatmentPlan = appointment.TreatmentPlan,
            ClinicalNotes = appointment.ClinicalNotes,
            Prescriptions = appointment.Prescriptions?
                .Select(PrescriptionItemViewModel.FromPrescription)
                .ToList() ?? new List<PrescriptionItemViewModel>(),
            ShowDoctorSection = audience == AppointmentDetailsAudience.Patient,
            ShowPatientSection = isStaffView,
            ShowClinicalSummary = audience == AppointmentDetailsAudience.Patient && hasClinicalSummary,
            CanReschedule = isStaffView && cancellable,
            CanCancel = isStaffView && cancellable,
            BackAction = isStaffView ? "AllAppointments" : "Appointments",
            BackLabel = isStaffView ? "Back to List" : "Back to Appointments"
        };
    }

    private static string FormatName(string? firstName, string? lastName) =>
        $"{firstName} {lastName}".Trim();

    private static string FormatDoctorName(string? firstName, string? lastName)
    {
        var name = FormatName(firstName, lastName);
        return string.IsNullOrEmpty(name) ? string.Empty : $"Dr. {name}";
    }
}

public class PrescriptionItemViewModel
{
    public string MedicationName { get; set; } = string.Empty;
    public string Dosage { get; set; } = string.Empty;
    public string Frequency { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;
    public string? Duration { get; set; }
    public int Quantity { get; set; }
    public DateTime PrescribedDate { get; set; }

    public static PrescriptionItemViewModel FromPrescription(Prescription prescription) =>
        new()
        {
            MedicationName = prescription.MedicationName,
            Dosage = prescription.Dosage,
            Frequency = prescription.Frequency,
            Status = prescription.Status,
            Duration = prescription.Duration,
            Quantity = prescription.Quantity,
            PrescribedDate = prescription.PrescribedDate
        };
}
