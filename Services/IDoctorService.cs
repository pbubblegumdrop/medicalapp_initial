using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace medicalapp.Services;

public interface IDoctorService
{
    Task<DoctorLookupResult> GetDoctorContextAsync(string userId, CancellationToken cancellationToken = default);

    Task<DoctorDashboardData> GetDashboardAsync(int doctorId, string doctorDisplayName, string specialization, CancellationToken cancellationToken = default);

    Task<PatientMedicalRecordViewModel?> GetPatientHistoryAsync(int doctorId, int patientId, CancellationToken cancellationToken = default);

    Task<DoctorAppointmentResult> UpdateClinicalNotesAsync(UpdateClinicalNotesRequest request, CancellationToken cancellationToken = default);

    Task<Appointment?> GetPrescribeAppointmentAsync(int doctorId, int appointmentId, CancellationToken cancellationToken = default);

    Task<DoctorMutationResult> CreatePrescriptionAsync(CreatePrescriptionRequest request, CancellationToken cancellationToken = default);

    Task<ConsentRequestResult> RequestReferralConsentAsync(int referralId, CancellationToken cancellationToken = default);

    Task<List<MedicalReportRequest>> GetReportRequestsAsync(int doctorId, CancellationToken cancellationToken = default);

    Task<GenerateReportViewModel?> BuildGenerateReportViewModelAsync(int doctorId, int requestId, string doctorDisplayName, CancellationToken cancellationToken = default);

    Task<DoctorMutationResult> ApproveReportRequestAsync(int requestId, int doctorId, string approvedBy, string reportContent, string summary, CancellationToken cancellationToken = default);

    Task<RejectReportRequestViewModel?> GetRejectReportViewModelAsync(int requestId, int doctorId, CancellationToken cancellationToken = default);

    Task<DoctorMutationResult> RejectReportRequestAsync(int requestId, int doctorId, string approvedBy, string rejectionReason, CancellationToken cancellationToken = default);

    Task<CreateReferralViewModel?> BuildCreateReferralViewModelAsync(int fromDoctorId, int patientId, CancellationToken cancellationToken = default);

    Task<List<SelectListItem>> GetReferralDoctorOptionsAsync(int fromDoctorId, CancellationToken cancellationToken = default);

    Task<ReferralCreationResult> CreateReferralAsync(CreateReferralRequest request, CancellationToken cancellationToken = default);

    Task<List<Referral>> GetIncomingReferralsAsync(int doctorId, CancellationToken cancellationToken = default);

    Task<DoctorMutationResult> AcceptReferralAsync(int referralId, int doctorId, CancellationToken cancellationToken = default);

    Task<DoctorMutationResult> RejectReferralAsync(int referralId, int doctorId, CancellationToken cancellationToken = default);

    Task<List<Patient>> GetMyPatientsAsync(int doctorId, CancellationToken cancellationToken = default);
}

public sealed class DoctorLookupResult
{
    public bool Success { get; init; }
    public bool UserNotFound { get; init; }
    public bool DoctorNotFound { get; init; }
    public ApplicationUser? User { get; init; }
    public Doctor? Doctor { get; init; }

    public static DoctorLookupResult Found(ApplicationUser user, Doctor doctor) =>
        new() { Success = true, User = user, Doctor = doctor };

    public static DoctorLookupResult MissingUser() =>
        new() { UserNotFound = true };

    public static DoctorLookupResult MissingDoctor(ApplicationUser user) =>
        new() { DoctorNotFound = true, User = user };
}

public sealed class DoctorDashboardData
{
    public DoctorDashboardViewModel ViewModel { get; init; } = new();
    public int PendingReferrals { get; init; }
}

public sealed class DoctorMutationResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }
    public bool Forbidden { get; init; }

    public static DoctorMutationResult Succeeded() => new() { Success = true };

    public static DoctorMutationResult NotFoundResult() => new() { NotFound = true };

    public static DoctorMutationResult ForbiddenResult() => new() { Forbidden = true };
}

public sealed class ConsentRequestResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }
    public string? PatientName { get; init; }

    public static ConsentRequestResult Succeeded(string patientName) =>
        new() { Success = true, PatientName = patientName };

    public static ConsentRequestResult ReferralNotFound() =>
        new() { NotFound = true };
}

public sealed class ReferralCreationResult
{
    public bool Success { get; init; }
    public int PatientId { get; init; }

    public static ReferralCreationResult Succeeded(int patientId) =>
        new() { Success = true, PatientId = patientId };
}

public sealed class UpdateClinicalNotesRequest
{
    public int AppointmentId { get; init; }
    public int DoctorId { get; init; }
    public string UpdatedByUserId { get; init; } = string.Empty;
    public string DoctorDisplayName { get; init; } = string.Empty;
    public string Diagnosis { get; init; } = string.Empty;
    public string TreatmentPlan { get; init; } = string.Empty;
    public string ClinicalNotes { get; init; } = string.Empty;
    public string PrivateNotes { get; init; } = string.Empty;
    public string BloodType { get; init; } = string.Empty;
    public string ChronicConditions { get; init; } = string.Empty;
    public string Allergies { get; init; } = string.Empty;
    public string Conditions { get; init; } = string.Empty;
    public string SpecialNotes { get; init; } = string.Empty;
    public string? RecordTitle { get; init; }
    public string? RecordType { get; init; }
    public IFormFile? MedicalFile { get; init; }
    public IFormFile? PrivateFile { get; init; }
}

public sealed class CreatePrescriptionRequest
{
    public int AppointmentId { get; init; }
    public int DoctorId { get; init; }
    public string MedicationName { get; init; } = string.Empty;
    public string Dosage { get; init; } = string.Empty;
    public string Frequency { get; init; } = string.Empty;
    public string Duration { get; init; } = string.Empty;
    public int Quantity { get; init; }
    public string Instructions { get; init; } = string.Empty;
    public bool IsRefillable { get; init; }
}

public sealed class CreateReferralRequest
{
    public int PatientId { get; init; }
    public int FromDoctorId { get; init; }
    public int ToDoctorId { get; init; }
    public string Reason { get; init; } = string.Empty;
    public string? Notes { get; init; }
    public bool RequireConsent { get; init; }
}
