using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace medicalapp.Services;

public interface IUserService
{
    Task<UserListResult> GetUsersAsync(string? searchTerm = null, CancellationToken cancellationToken = default);

    Task<UserDetailsViewModel?> GetUserDetailsAsync(string userId, CancellationToken cancellationToken = default);

    Task<UpdateRolesResult> UpdateRolesAsync(
        string userId,
        IReadOnlyList<string>? roles,
        CancellationToken cancellationToken = default);

    Task<UserCreationResult> CreatePatientAsync(
        CreatePatientRequest request,
        CancellationToken cancellationToken = default);

    Task<UserCreationResult> CreateStaffUserAsync(
        CreateStaffUserRequest request,
        CancellationToken cancellationToken = default);

    Task<List<InsuranceProvider>> GetActiveInsuranceProvidersAsync(CancellationToken cancellationToken = default);

    Task<List<Patient>> SearchPatientsAsync(string? searchTerm, CancellationToken cancellationToken = default);

    Task<Patient?> GetPatientByIdAsync(int patientId, CancellationToken cancellationToken = default);

    Task<UpdatePatientDemographicsViewModel?> GetUpdatePatientDemographicsAsync(
        int patientId,
        CancellationToken cancellationToken = default);

    Task<PatientDemographicsResult> UpdatePatientDemographicsAsync(
        UpdatePatientDemographicsRequest request,
        CancellationToken cancellationToken = default);

    Task<ConsentRecordResult> RecordConsentAsync(
        int consentId,
        string method,
        string signedBy,
        CancellationToken cancellationToken = default);

    Task<PatientLookupResult> GetPatientContextAsync(string userId, CancellationToken cancellationToken = default);

    Task<PatientDashboardViewModel?> GetPatientDashboardAsync(
        int patientId,
        string fullName,
        CancellationToken cancellationToken = default);

    Task<MedicalReportFormResult> BuildMedicalReportRequestFormAsync(
        int patientId,
        CancellationToken cancellationToken = default);

    Task PopulateMedicalReportRequestFormAsync(
        MedicalReportRequestViewModel model,
        int patientId,
        CancellationToken cancellationToken = default);

    Task<MedicalReportRequestResult> CreateMedicalReportRequestAsync(
        CreateMedicalReportRequest request,
        CancellationToken cancellationToken = default);

    Task<List<MedicalReportRequest>> GetMedicalReportRequestsForPatientAsync(
        int patientId,
        CancellationToken cancellationToken = default);

    Task<PatientMedicalReportDetailsViewModel?> GetMedicalReportDetailsForPatientAsync(
        int patientId,
        int requestId,
        CancellationToken cancellationToken = default);

    Task<MedicalReportRequest?> GetApprovedMedicalReportForDownloadAsync(
        int patientId,
        int requestId,
        CancellationToken cancellationToken = default);

    Task<PublicDoctorSearchResult> SearchPublicDoctorsAsync(
        string? searchTerm = null,
        string? specialty = null,
        CancellationToken cancellationToken = default);

    Task<UserProfileViewModel?> GetUserProfileAsync(
        string userId,
        CancellationToken cancellationToken = default);

    Task<ProfileUpdateResult> UpdateUserProfileAsync(
        UpdateUserProfileRequest request,
        CancellationToken cancellationToken = default);

    Task<PasswordChangeResult> ChangePasswordAsync(
        string userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default);
}

public sealed class CreatePatientRequest
{
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string ICNumber { get; init; } = string.Empty;
    public string Gender { get; init; } = string.Empty;
    public DateTime DateOfBirth { get; init; }
    public string Password { get; init; } = string.Empty;
    public string? EmergencyContactName { get; init; }
    public string? EmergencyContactPhone { get; init; }
    public string? EmergencyContactRelationship { get; init; }
    public string? InsuranceProvider { get; init; }
    public string? InsurancePolicyNumber { get; init; }
    public DateTime? InsuranceExpiryDate { get; init; }
}

public sealed class CreateStaffUserRequest
{
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string ICNumber { get; init; } = string.Empty;
    public string Gender { get; init; } = string.Empty;
    public DateTime DateOfBirth { get; init; }
    public string Password { get; init; } = string.Empty;
    public string Role { get; init; } = string.Empty;
    public string? VerifiedBy { get; init; }
    public string? Specialization { get; init; }
    public string? Department { get; init; }
    public string? LicenseNumber { get; init; }
    public int YearsOfExperience { get; init; }
    public decimal ConsultationFee { get; init; }
    public string? Bio { get; init; }
}

public sealed class UserListResult
{
    public List<ApplicationUser> Users { get; init; } = new();
    public Dictionary<string, List<string>> UserRoles { get; init; } = new();
}

public sealed class UserCreationResult
{
    public bool Success { get; init; }
    public bool EmailAlreadyExists { get; init; }
    public string? UserId { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public static UserCreationResult Succeeded(string userId) =>
        new() { Success = true, UserId = userId };

    public static UserCreationResult DuplicateEmail() =>
        new() { EmailAlreadyExists = true };

    public static UserCreationResult Failed(IEnumerable<string> errors) =>
        new() { Errors = errors.ToList() };
}

public sealed class UpdateRolesResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }

    public static UpdateRolesResult Succeeded() => new() { Success = true };

    public static UpdateRolesResult UserNotFound() => new() { NotFound = true };
}

public sealed class UpdatePatientDemographicsRequest
{
    public int PatientId { get; init; }
    public string PhoneNumber { get; init; } = string.Empty;
    public string Email { get; init; } = string.Empty;
    public string? EmergencyContactName { get; init; }
    public string? EmergencyContactPhone { get; init; }
    public string? EmergencyContactRelationship { get; init; }
    public string? InsuranceProvider { get; init; }
    public string? InsurancePolicyNumber { get; init; }
    public DateTime? InsuranceExpiryDate { get; init; }
}

public sealed class PatientDemographicsResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }

    public static PatientDemographicsResult Succeeded() => new() { Success = true };

    public static PatientDemographicsResult PatientNotFound() => new() { NotFound = true };
}

public sealed class ConsentRecordResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }

    public static ConsentRecordResult Succeeded() => new() { Success = true };

    public static ConsentRecordResult ConsentNotFound() => new() { NotFound = true };
}

public sealed class PatientLookupResult
{
    public bool Success { get; init; }
    public bool UserNotFound { get; init; }
    public bool PatientNotFound { get; init; }
    public ApplicationUser? User { get; init; }
    public Patient? Patient { get; init; }

    public static PatientLookupResult Found(ApplicationUser user, Patient patient) =>
        new() { Success = true, User = user, Patient = patient };

    public static PatientLookupResult MissingUser() =>
        new() { UserNotFound = true };

    public static PatientLookupResult MissingPatient(ApplicationUser user) =>
        new() { PatientNotFound = true, User = user };
}

public sealed class MedicalReportFormResult
{
    public MedicalReportRequestViewModel? ViewModel { get; init; }
    public bool PatientNotFound { get; init; }
    public bool NoEligibleDoctors { get; init; }

    public static MedicalReportFormResult NotFound() =>
        new() { PatientNotFound = true };

    public static MedicalReportFormResult NoDoctors() =>
        new() { NoEligibleDoctors = true };

    public static MedicalReportFormResult Ready(MedicalReportRequestViewModel viewModel) =>
        new() { ViewModel = viewModel };
}

public sealed class CreateMedicalReportRequest
{
    public int PatientId { get; init; }
    public int DoctorId { get; init; }
    public string Reason { get; init; } = string.Empty;
    public DateTime? DateFrom { get; init; }
    public DateTime? DateTo { get; init; }
}

public sealed class MedicalReportRequestResult
{
    public bool Success { get; init; }
    public bool PatientNotFound { get; init; }

    public static MedicalReportRequestResult Succeeded() => new() { Success = true };

    public static MedicalReportRequestResult NotFound() => new() { PatientNotFound = true };
}

public sealed class PublicDoctorSearchResult
{
    public List<Doctor> Doctors { get; init; } = new();
    public List<string> Specialties { get; init; } = new();
    public string SelectedSpecialty { get; init; } = "All";
    public string? SearchTerm { get; init; }
}

public sealed class UpdateUserProfileRequest
{
    public string UserId { get; init; } = string.Empty;
    public string FirstName { get; init; } = string.Empty;
    public string LastName { get; init; } = string.Empty;
    public string? PhoneNumber { get; init; }
    public string? Address { get; init; }
    public string? Role { get; init; }
    public Doctor? DoctorInfo { get; init; }
    public Patient? PatientInfo { get; init; }
}

public sealed class ProfileUpdateResult
{
    public bool Success { get; init; }
    public bool UserNotFound { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public static ProfileUpdateResult Succeeded() => new() { Success = true };

    public static ProfileUpdateResult NotFound() => new() { UserNotFound = true };

    public static ProfileUpdateResult Failed(IEnumerable<string> errors) =>
        new() { Errors = errors.ToList() };
}

public sealed class PasswordChangeResult
{
    public bool Success { get; init; }
    public bool UserNotFound { get; init; }
    public IReadOnlyList<string> Errors { get; init; } = Array.Empty<string>();

    public static PasswordChangeResult Succeeded() => new() { Success = true };

    public static PasswordChangeResult NotFound() => new() { UserNotFound = true };

    public static PasswordChangeResult Failed(IEnumerable<string> errors) =>
        new() { Errors = errors.ToList() };
}
