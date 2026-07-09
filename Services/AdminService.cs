using medicalapp.Data;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace medicalapp.Services;

public class AdminService : IAdminService
{
    private static readonly string[] DefaultDepartments =
    {
        "Cardiology Department",
        "Pediatrics Department",
        "Orthopedics Department",
        "Neurology Department",
        "Dermatology Department",
        "Ophthalmology Department",
        "ENT Department",
        "Psychiatry Department"
    };

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly string _departmentsFilePath;

    public AdminService(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
        _departmentsFilePath = Path.Combine(Directory.GetCurrentDirectory(), "departments.json");
    }

    public async Task<AdminDashboardViewModel> GetDashboardAsync(CancellationToken cancellationToken = default)
    {
        var statusCounts = await _context.Appointments
            .GroupBy(a => a.Status)
            .Select(g => new { Status = g.Key, Count = g.Count() })
            .ToListAsync(cancellationToken);

        var statusMap = statusCounts.ToDictionary(x => x.Status, x => x.Count, StringComparer.OrdinalIgnoreCase);

        int CountForStatus(string status) =>
            statusMap.TryGetValue(status, out var count) ? count : 0;

        var appointmentStatusChart = new List<DashboardChartCountItem>
        {
            new() { Label = "Pending", Count = CountForStatus("Pending"), Color = "#ffc107" },
            new() { Label = "Confirmed", Count = CountForStatus("Confirmed"), Color = "#28a745" },
            new() { Label = "In Progress", Count = CountForStatus("InProgress"), Color = "#17a2b8" },
            new() { Label = "Completed", Count = CountForStatus("Completed"), Color = "#6c757d" },
            new() { Label = "Cancelled", Count = CountForStatus("Cancelled"), Color = "#dc3545" }
        };

        var paidInvoices = await _context.Invoices
            .Where(i => i.Status == "Paid")
            .Select(i => new { i.TotalAmount, RevenueDate = i.PaymentDate ?? i.IssueDate })
            .ToListAsync(cancellationToken);

        var monthStarts = Enumerable.Range(0, 6)
            .Select(offset =>
            {
                var date = DateTime.Today.AddMonths(-5 + offset);
                return new DateTime(date.Year, date.Month, 1);
            })
            .ToList();

        var monthlyRevenueChart = monthStarts.Select(monthStart =>
        {
            var monthEnd = monthStart.AddMonths(1);
            var total = paidInvoices
                .Where(i => i.RevenueDate >= monthStart && i.RevenueDate < monthEnd)
                .Sum(i => i.TotalAmount);

            return new DashboardChartAmountItem
            {
                Label = monthStart.ToString("MMM"),
                Amount = total
            };
        }).ToList();

        return new AdminDashboardViewModel
        {
            TotalUsers = await _userManager.Users.CountAsync(cancellationToken),
            TotalPatients = await _context.Patients.CountAsync(cancellationToken),
            TotalDoctors = await _context.Doctors.CountAsync(cancellationToken),
            TotalAppointments = await _context.Appointments.CountAsync(cancellationToken),
            TodayAppointments = await _context.Appointments
                .CountAsync(a => a.AppointmentDate.Date == DateTime.Today, cancellationToken),
            PendingAppointments = CountForStatus("Pending"),
            RecentUsers = await _userManager.Users
                .OrderByDescending(u => u.CreatedAt)
                .Take(5)
                .ToListAsync(cancellationToken),
            RecentAppointments = await _context.Appointments
                .Include(a => a.Patient)
                    .ThenInclude(p => p.User)
                .Include(a => a.Doctor)
                    .ThenInclude(d => d.User)
                .OrderByDescending(a => a.CreatedAt)
                .Take(5)
                .ToListAsync(cancellationToken),
            AppointmentStatusChart = appointmentStatusChart,
            MonthlyRevenueChart = monthlyRevenueChart
        };
    }

    public Task<IReadOnlyList<string>> GetDepartmentsAsync(CancellationToken cancellationToken = default) =>
        Task.FromResult<IReadOnlyList<string>>(LoadDepartments());

    public Task<DepartmentMutationResult> AddDepartmentAsync(
        string departmentName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(departmentName))
        {
            return Task.FromResult(DepartmentMutationResult.Duplicate(departmentName));
        }

        var departments = LoadDepartments();
        if (departments.Contains(departmentName, StringComparer.OrdinalIgnoreCase))
        {
            return Task.FromResult(DepartmentMutationResult.Duplicate(departmentName));
        }

        departments.Add(departmentName);
        SaveDepartments(departments);
        return Task.FromResult(DepartmentMutationResult.Added(departmentName));
    }

    public async Task<DepartmentMutationResult> DeleteDepartmentAsync(
        string departmentName,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(departmentName))
        {
            return DepartmentMutationResult.Deleted(departmentName);
        }

        var hasDoctors = await _context.Doctors
            .AnyAsync(d => d.Department == departmentName, cancellationToken);

        if (hasDoctors)
        {
            return DepartmentMutationResult.BlockedByDoctors(departmentName);
        }

        var departments = LoadDepartments();
        if (departments.Remove(departmentName))
        {
            SaveDepartments(departments);
        }

        return DepartmentMutationResult.Deleted(departmentName);
    }

    public async Task<InsuranceAnalyticsPageData> GetInsuranceAnalyticsAsync(
        CancellationToken cancellationToken = default)
    {
        var patientsWithInsurance = await _context.Patients
            .Where(p => !string.IsNullOrEmpty(p.InsuranceProvider))
            .ToListAsync(cancellationToken);

        var groups = patientsWithInsurance
            .GroupBy(p => p.InsuranceProvider!)
            .Select(g => new InsuranceAnalyticsViewModel
            {
                Provider = g.Key,
                PatientCount = g.Count(),
                Percentage = patientsWithInsurance.Count == 0
                    ? 0
                    : (double)g.Count() / patientsWithInsurance.Count * 100
            })
            .OrderByDescending(g => g.PatientCount)
            .ToList();

        var totalPatients = await _context.Patients.CountAsync(cancellationToken);
        var providers = await _context.InsuranceProviders
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);

        var patientCounts = await _context.Patients
            .Where(p => p.InsuranceProvider != null)
            .GroupBy(p => p.InsuranceProvider!)
            .Select(g => new { Provider = g.Key, Count = g.Count() })
            .ToDictionaryAsync(x => x.Provider, x => x.Count, cancellationToken);

        foreach (var provider in providers)
        {
            patientCounts.TryAdd(provider.Name, 0);
        }

        return new InsuranceAnalyticsPageData
        {
            Groups = groups,
            TotalPatients = totalPatients,
            PatientsWithInsurance = patientsWithInsurance.Count,
            PatientsWithoutInsurance = totalPatients - patientsWithInsurance.Count,
            Providers = providers,
            PatientCountsByProvider = patientCounts
        };
    }

    public async Task<InsuranceProviderResult> AddInsuranceProviderAsync(
        string name,
        string? code,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return InsuranceProviderResult.MissingName();
        }

        var existing = await _context.InsuranceProviders
            .FirstOrDefaultAsync(p => p.Name == name, cancellationToken);

        if (existing != null)
        {
            return InsuranceProviderResult.Duplicate(name);
        }

        var provider = new InsuranceProvider
        {
            Name = name,
            Code = code ?? name[..Math.Min(2, name.Length)].ToUpperInvariant(),
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        _context.InsuranceProviders.Add(provider);
        await _context.SaveChangesAsync(cancellationToken);

        return InsuranceProviderResult.Added(name);
    }

    public async Task<NcdDashboardData> GetNcdDashboardAsync(CancellationToken cancellationToken = default)
    {
        var fiveDaysAgo = DateTime.Now.AddDays(-5);

        var highRiskPatients = await _context.Patients
            .Include(p => p.User)
            .Where(p => p.IsHighRiskNCD)
            .OrderBy(p => p.User.LastName)
            .ToListAsync(cancellationToken);

        var overdueCount = highRiskPatients
            .Count(p => p.LastFollowUpDate == null || p.LastFollowUpDate < fiveDaysAgo);

        return new NcdDashboardData
        {
            HighRiskPatients = highRiskPatients,
            OverdueCount = overdueCount
        };
    }

    public async Task<FollowUpResult> SendFollowUpAsync(
        int patientId,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == patientId, cancellationToken);

        if (patient == null)
        {
            return FollowUpResult.PatientNotFound();
        }

        patient.LastFollowUpDate = DateTime.Now;
        await _context.SaveChangesAsync(cancellationToken);

        var patientName = $"{patient.User?.FirstName} {patient.User?.LastName}".Trim();
        return FollowUpResult.Succeeded(patientName);
    }

    private List<string> LoadDepartments()
    {
        if (!File.Exists(_departmentsFilePath))
        {
            var defaultDepartments = DefaultDepartments.ToList();
            SaveDepartments(defaultDepartments);
            return defaultDepartments;
        }

        try
        {
            var json = File.ReadAllText(_departmentsFilePath);
            return System.Text.Json.JsonSerializer.Deserialize<List<string>>(json) ?? new List<string>();
        }
        catch
        {
            return new List<string>();
        }
    }

    private void SaveDepartments(List<string> departments)
    {
        try
        {
            var json = System.Text.Json.JsonSerializer.Serialize(
                departments,
                new System.Text.Json.JsonSerializerOptions { WriteIndented = true });
            File.WriteAllText(_departmentsFilePath, json);
        }
        catch
        {
            // Ignore file write failures for now.
        }
    }
}
