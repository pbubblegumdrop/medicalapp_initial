using medicalapp.Models;
using medicalapp.Models.ViewModels;

namespace medicalapp.Services;

public interface IAdminService
{
    Task<AdminDashboardViewModel> GetDashboardAsync(CancellationToken cancellationToken = default);

    Task<IReadOnlyList<string>> GetDepartmentsAsync(CancellationToken cancellationToken = default);

    Task<DepartmentMutationResult> AddDepartmentAsync(string departmentName, CancellationToken cancellationToken = default);

    Task<DepartmentMutationResult> DeleteDepartmentAsync(string departmentName, CancellationToken cancellationToken = default);

    Task<InsuranceAnalyticsPageData> GetInsuranceAnalyticsAsync(CancellationToken cancellationToken = default);

    Task<InsuranceProviderResult> AddInsuranceProviderAsync(string name, string? code, CancellationToken cancellationToken = default);

    Task<NcdDashboardData> GetNcdDashboardAsync(CancellationToken cancellationToken = default);

    Task<FollowUpResult> SendFollowUpAsync(int patientId, CancellationToken cancellationToken = default);

    SystemSettingsViewModel GetSettings();

    bool TryUpdateSettings(SystemSettingsViewModel model);
}

public sealed class DepartmentMutationResult
{
    public bool Success { get; init; }
    public bool AlreadyExists { get; init; }
    public bool HasAssignedDoctors { get; init; }
    public string? DepartmentName { get; init; }

    public static DepartmentMutationResult Added(string name) =>
        new() { Success = true, DepartmentName = name };

    public static DepartmentMutationResult Duplicate(string name) =>
        new() { AlreadyExists = true, DepartmentName = name };

    public static DepartmentMutationResult BlockedByDoctors(string name) =>
        new() { HasAssignedDoctors = true, DepartmentName = name };

    public static DepartmentMutationResult Deleted(string name) =>
        new() { Success = true, DepartmentName = name };
}

public sealed class InsuranceAnalyticsPageData
{
    public List<InsuranceAnalyticsViewModel> Groups { get; init; } = new();
    public int TotalPatients { get; init; }
    public int PatientsWithInsurance { get; init; }
    public int PatientsWithoutInsurance { get; init; }
    public List<InsuranceProvider> Providers { get; init; } = new();
    public Dictionary<string, int> PatientCountsByProvider { get; init; } = new();
}

public sealed class InsuranceProviderResult
{
    public bool Success { get; init; }
    public bool NameRequired { get; init; }
    public bool AlreadyExists { get; init; }
    public string? ProviderName { get; init; }

    public static InsuranceProviderResult Added(string name) =>
        new() { Success = true, ProviderName = name };

    public static InsuranceProviderResult MissingName() =>
        new() { NameRequired = true };

    public static InsuranceProviderResult Duplicate(string name) =>
        new() { AlreadyExists = true, ProviderName = name };
}

public sealed class NcdDashboardData
{
    public List<Patient> HighRiskPatients { get; init; } = new();
    public int OverdueCount { get; init; }
}

public sealed class FollowUpResult
{
    public bool Success { get; init; }
    public bool NotFound { get; init; }
    public string? PatientName { get; init; }

    public static FollowUpResult Succeeded(string patientName) =>
        new() { Success = true, PatientName = patientName };

    public static FollowUpResult PatientNotFound() =>
        new() { NotFound = true };
}
