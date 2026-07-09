using medicalapp.Data;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace medicalapp.Services;

public class UserService : IUserService
{
    private const string DefaultClinicName = "SmartClinic Hospital";
    private const string DefaultClinicAddress = "123 Jalan Medik, 47100 Puchong";
    private const string DefaultClinicPhone = "03-1234 5678";

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;
    private readonly RoleManager<IdentityRole> _roleManager;

    public UserService(
        ApplicationDbContext context,
        UserManager<ApplicationUser> userManager,
        RoleManager<IdentityRole> roleManager)
    {
        _context = context;
        _userManager = userManager;
        _roleManager = roleManager;
    }

    public async Task<UserListResult> GetUsersAsync(
        string? searchTerm = null,
        CancellationToken cancellationToken = default)
    {
        var query = _userManager.Users.AsQueryable();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(u =>
                u.Email!.Contains(searchTerm) ||
                u.FirstName.Contains(searchTerm) ||
                u.LastName.Contains(searchTerm));
        }

        var users = await query
            .OrderBy(u => u.FirstName)
            .ToListAsync(cancellationToken);

        var userIds = users.Select(u => u.Id).ToList();
        var userRoles = await (
            from userRole in _context.UserRoles
            join role in _context.Roles on userRole.RoleId equals role.Id
            where userIds.Contains(userRole.UserId)
            select new { userRole.UserId, RoleName = role.Name })
            .ToListAsync(cancellationToken);

        var rolesByUser = userIds.ToDictionary(
            id => id,
            id => userRoles
                .Where(r => r.UserId == id && r.RoleName != null)
                .Select(r => r.RoleName!)
                .ToList());

        return new UserListResult
        {
            Users = users,
            UserRoles = rolesByUser
        };
    }

    public async Task<UserDetailsViewModel?> GetUserDetailsAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);
        var allRoles = await _roleManager.Roles.ToListAsync(cancellationToken);

        return new UserDetailsViewModel
        {
            User = user,
            CurrentRoles = roles.ToList(),
            AllRoles = allRoles.Select(r => r.Name!).ToList()
        };
    }

    public async Task<UpdateRolesResult> UpdateRolesAsync(
        string userId,
        IReadOnlyList<string>? roles,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return UpdateRolesResult.UserNotFound();
        }

        var currentRoles = await _userManager.GetRolesAsync(user);
        await _userManager.RemoveFromRolesAsync(user, currentRoles);

        if (roles != null && roles.Count > 0)
        {
            await _userManager.AddToRolesAsync(user, roles);
        }

        return UpdateRolesResult.Succeeded();
    }

    public async Task<UserCreationResult> CreatePatientAsync(
        CreatePatientRequest request,
        CancellationToken cancellationToken = default)
    {
        var existingUser = await _userManager.FindByEmailAsync(request.Email);
        if (existingUser != null)
        {
            return UserCreationResult.DuplicateEmail();
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            FirstName = request.FirstName,
            LastName = request.LastName,
            ICNumber = request.ICNumber,
            Gender = request.Gender,
            DateOfBirth = request.DateOfBirth,
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            return UserCreationResult.Failed(result.Errors.Select(e => e.Description));
        }

        await _userManager.AddToRoleAsync(user, "Patient");

        var patient = new Patient
        {
            UserId = user.Id,
            EmergencyContactName = request.EmergencyContactName,
            EmergencyContactPhone = request.EmergencyContactPhone,
            EmergencyContactRelationship = request.EmergencyContactRelationship,
            InsuranceProvider = request.InsuranceProvider,
            InsurancePolicyNumber = request.InsurancePolicyNumber,
            InsuranceExpiryDate = request.InsuranceExpiryDate,
            CreatedAt = DateTime.Now
        };

        _context.Patients.Add(patient);
        await _context.SaveChangesAsync(cancellationToken);

        return UserCreationResult.Succeeded(user.Id);
    }

    public async Task<UserCreationResult> CreateStaffUserAsync(
        CreateStaffUserRequest request,
        CancellationToken cancellationToken = default)
    {
        var existingUser = await _userManager.FindByEmailAsync(request.Email);
        if (existingUser != null)
        {
            return UserCreationResult.DuplicateEmail();
        }

        var user = new ApplicationUser
        {
            UserName = request.Email,
            Email = request.Email,
            FirstName = request.FirstName,
            LastName = request.LastName,
            ICNumber = request.ICNumber,
            Gender = request.Gender,
            DateOfBirth = request.DateOfBirth,
            IsActive = true,
            CreatedAt = DateTime.Now
        };

        var result = await _userManager.CreateAsync(user, request.Password);
        if (!result.Succeeded)
        {
            return UserCreationResult.Failed(result.Errors.Select(e => e.Description));
        }

        await _userManager.AddToRoleAsync(user, request.Role);

        Doctor? doctor = null;
        if (request.Role == "Doctor")
        {
            doctor = new Doctor
            {
                UserId = user.Id,
                Specialization = request.Specialization ?? "General",
                Department = request.Department ?? "General",
                LicenseNumber = request.LicenseNumber ?? "PENDING",
                IsVerified = true,
                VerifiedAt = DateTime.Now,
                VerifiedBy = request.VerifiedBy,
                ConsultationFee = request.ConsultationFee > 0 ? request.ConsultationFee : 100.00m,
                YearsOfExperience = request.YearsOfExperience,
                Bio = request.Bio ?? string.Empty,
                ClinicName = DefaultClinicName,
                ClinicAddress = DefaultClinicAddress,
                ClinicPhone = DefaultClinicPhone
            };
            _context.Doctors.Add(doctor);
        }

        await _context.SaveChangesAsync(cancellationToken);

        if (doctor != null)
        {
            _context.Schedules.AddRange(ScheduleService.CreateDefaultSchedules(doctor.Id));
            await _context.SaveChangesAsync(cancellationToken);
        }

        return UserCreationResult.Succeeded(user.Id);
    }

    public async Task<List<InsuranceProvider>> GetActiveInsuranceProvidersAsync(
        CancellationToken cancellationToken = default)
    {
        return await _context.InsuranceProviders
            .Where(p => p.IsActive)
            .OrderBy(p => p.Name)
            .ToListAsync(cancellationToken);
    }

    public async Task<List<Patient>> SearchPatientsAsync(
        string? searchTerm,
        CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrEmpty(searchTerm))
        {
            return new List<Patient>();
        }

        return await _context.Patients
            .Include(p => p.User)
            .Where(p =>
                p.User.FirstName.Contains(searchTerm) ||
                p.User.LastName.Contains(searchTerm) ||
                p.User.ICNumber.Contains(searchTerm) ||
                p.User.Email.Contains(searchTerm) ||
                p.User.PhoneNumber.Contains(searchTerm))
            .OrderBy(p => p.User.FirstName)
            .ToListAsync(cancellationToken);
    }

    public async Task<Patient?> GetPatientByIdAsync(
        int patientId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Patients
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == patientId, cancellationToken);
    }

    public async Task<UpdatePatientDemographicsViewModel?> GetUpdatePatientDemographicsAsync(
        int patientId,
        CancellationToken cancellationToken = default)
    {
        var patient = await GetPatientByIdAsync(patientId, cancellationToken);
        if (patient == null)
        {
            return null;
        }

        return new UpdatePatientDemographicsViewModel
        {
            PatientId = patient.Id,
            FirstName = patient.User.FirstName,
            LastName = patient.User.LastName,
            ICNumber = patient.User.ICNumber,
            PhoneNumber = patient.User.PhoneNumber,
            Email = patient.User.Email,
            EmergencyContactName = patient.EmergencyContactName,
            EmergencyContactPhone = patient.EmergencyContactPhone,
            EmergencyContactRelationship = patient.EmergencyContactRelationship,
            InsuranceProvider = patient.InsuranceProvider,
            InsurancePolicyNumber = patient.InsurancePolicyNumber,
            InsuranceExpiryDate = patient.InsuranceExpiryDate
        };
    }

    public async Task<PatientDemographicsResult> UpdatePatientDemographicsAsync(
        UpdatePatientDemographicsRequest request,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == request.PatientId, cancellationToken);

        if (patient == null)
        {
            return PatientDemographicsResult.PatientNotFound();
        }

        patient.User.PhoneNumber = request.PhoneNumber;
        patient.User.Email = request.Email;
        patient.EmergencyContactName = request.EmergencyContactName;
        patient.EmergencyContactPhone = request.EmergencyContactPhone;
        patient.EmergencyContactRelationship = request.EmergencyContactRelationship;
        patient.InsuranceProvider = request.InsuranceProvider;
        patient.InsurancePolicyNumber = request.InsurancePolicyNumber;
        patient.InsuranceExpiryDate = request.InsuranceExpiryDate;

        await _context.SaveChangesAsync(cancellationToken);
        return PatientDemographicsResult.Succeeded();
    }

    public async Task<ConsentRecordResult> RecordConsentAsync(
        int consentId,
        string method,
        string signedBy,
        CancellationToken cancellationToken = default)
    {
        var consent = await _context.PatientConsents.FindAsync([consentId], cancellationToken);
        if (consent == null)
        {
            return ConsentRecordResult.ConsentNotFound();
        }

        consent.Status = "Signed";
        consent.SignedDate = DateTime.Now;
        consent.SignatureMethod = method;
        consent.SignedBy = signedBy;

        await _context.SaveChangesAsync(cancellationToken);
        return ConsentRecordResult.Succeeded();
    }

    public async Task<PatientLookupResult> GetPatientContextAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return PatientLookupResult.MissingUser();
        }

        var patient = await _context.Patients
            .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

        if (patient == null)
        {
            return PatientLookupResult.MissingPatient(user);
        }

        return PatientLookupResult.Found(user, patient);
    }

    public async Task<PatientDashboardViewModel?> GetPatientDashboardAsync(
        int patientId,
        string fullName,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .Include(p => p.Appointments)
                .ThenInclude(a => a.Doctor)
                .ThenInclude(d => d.User)
            .FirstOrDefaultAsync(p => p.Id == patientId, cancellationToken);

        if (patient == null)
        {
            return null;
        }

        var appointments = patient.Appointments ?? new List<Appointment>();
        var activePrescriptions = await _context.Prescriptions
            .Where(p => p.PatientId == patientId && p.Status == "Active")
            .ToListAsync(cancellationToken);

        var approvedReportCount = await _context.MedicalReportRequests
            .CountAsync(r => r.PatientId == patientId && r.Status == "Approved", cancellationToken);

        return new PatientDashboardViewModel
        {
            PatientId = patient.Id,
            FullName = fullName,
            UpcomingAppointments = appointments
                .Where(a => a.AppointmentDate >= DateTime.Today && a.Status != "Cancelled")
                .OrderBy(a => a.AppointmentDate)
                .Take(3)
                .ToList(),
            PastAppointments = appointments
                .Where(a => a.AppointmentDate < DateTime.Today || a.Status == "Completed")
                .OrderByDescending(a => a.AppointmentDate)
                .Take(3)
                .ToList(),
            UpcomingCount = appointments
                .Count(a => a.AppointmentDate >= DateTime.Today && a.Status != "Cancelled"),
            PastCount = appointments
                .Count(a => a.AppointmentDate < DateTime.Today || a.Status == "Completed"),
            ActivePrescriptions = activePrescriptions,
            ApprovedReportCount = approvedReportCount
        };
    }

    public async Task<MedicalReportFormResult> BuildMedicalReportRequestFormAsync(
        int patientId,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .Include(p => p.Appointments)
                .ThenInclude(a => a.Doctor)
                .ThenInclude(d => d.User)
            .FirstOrDefaultAsync(p => p.Id == patientId, cancellationToken);

        if (patient == null)
        {
            return MedicalReportFormResult.NotFound();
        }

        var doctorList = (patient.Appointments ?? new List<Appointment>())
            .Where(a => a.Status == "Completed" || a.Status == "Confirmed")
            .Select(a => a.Doctor)
            .DistinctBy(d => d.Id)
            .ToList();

        if (doctorList.Count == 0)
        {
            return MedicalReportFormResult.NoDoctors();
        }

        return MedicalReportFormResult.Ready(new MedicalReportRequestViewModel
        {
            Doctors = doctorList.Select(d => new SelectListItem
            {
                Value = d.Id.ToString(),
                Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization} ({d.Department})"
            }).ToList()
        });
    }

    public async Task PopulateMedicalReportRequestFormAsync(
        MedicalReportRequestViewModel model,
        int patientId,
        CancellationToken cancellationToken = default)
    {
        var form = await BuildMedicalReportRequestFormAsync(patientId, cancellationToken);
        if (form.ViewModel != null)
        {
            model.Doctors = form.ViewModel.Doctors;
        }
    }

    public async Task<MedicalReportRequestResult> CreateMedicalReportRequestAsync(
        CreateMedicalReportRequest request,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .FirstOrDefaultAsync(p => p.Id == request.PatientId, cancellationToken);

        if (patient == null)
        {
            return MedicalReportRequestResult.NotFound();
        }

        _context.MedicalReportRequests.Add(new MedicalReportRequest
        {
            PatientId = request.PatientId,
            DoctorId = request.DoctorId,
            Reason = request.Reason,
            DateFrom = request.DateFrom,
            DateTo = request.DateTo,
            Status = "Pending",
            RequestDate = DateTime.Now
        });

        await _context.SaveChangesAsync(cancellationToken);
        return MedicalReportRequestResult.Succeeded();
    }

    public async Task<List<MedicalReportRequest>> GetMedicalReportRequestsForPatientAsync(
        int patientId,
        CancellationToken cancellationToken = default)
    {
        return await _context.MedicalReportRequests
            .Include(r => r.Doctor)
                .ThenInclude(d => d.User)
            .Where(r => r.PatientId == patientId)
            .OrderByDescending(r => r.RequestDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<PatientMedicalReportDetailsViewModel?> GetMedicalReportDetailsForPatientAsync(
        int patientId,
        int requestId,
        CancellationToken cancellationToken = default)
    {
        var request = await _context.MedicalReportRequests
            .Include(r => r.Doctor)
                .ThenInclude(d => d.User)
            .FirstOrDefaultAsync(r => r.Id == requestId && r.PatientId == patientId, cancellationToken);

        return request == null
            ? null
            : PatientMedicalReportDetailsViewModel.FromRequest(request);
    }

    public async Task<MedicalReportRequest?> GetApprovedMedicalReportForDownloadAsync(
        int patientId,
        int requestId,
        CancellationToken cancellationToken = default)
    {
        return await _context.MedicalReportRequests
            .Include(r => r.Doctor)
                .ThenInclude(d => d.User)
            .FirstOrDefaultAsync(
                r => r.Id == requestId && r.PatientId == patientId && r.Status == "Approved",
                cancellationToken);
    }

    public async Task<PublicDoctorSearchResult> SearchPublicDoctorsAsync(
        string? searchTerm = null,
        string? specialty = null,
        CancellationToken cancellationToken = default)
    {
        var query = _context.Doctors
            .Include(d => d.User)
            .Where(d => d.IsVerified)
            .AsQueryable();

        if (!string.IsNullOrEmpty(searchTerm))
        {
            query = query.Where(d =>
                d.User.FirstName.Contains(searchTerm) ||
                d.User.LastName.Contains(searchTerm) ||
                d.Specialization.Contains(searchTerm));
        }

        if (!string.IsNullOrEmpty(specialty) && specialty != "All")
        {
            query = query.Where(d => d.Specialization == specialty);
        }

        var doctors = await query.ToListAsync(cancellationToken);

        var specialties = await _context.Doctors
            .Where(d => d.IsVerified && d.Specialization != null)
            .Select(d => d.Specialization!)
            .Distinct()
            .OrderBy(s => s)
            .ToListAsync(cancellationToken);

        return new PublicDoctorSearchResult
        {
            Doctors = doctors,
            Specialties = specialties,
            SelectedSpecialty = specialty ?? "All",
            SearchTerm = searchTerm
        };
    }

    public async Task<UserProfileViewModel?> GetUserProfileAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return null;
        }

        var roles = await _userManager.GetRolesAsync(user);
        var role = roles.FirstOrDefault();

        var viewModel = new UserProfileViewModel
        {
            UserId = user.Id,
            Email = user.Email ?? string.Empty,
            FirstName = user.FirstName,
            LastName = user.LastName,
            PhoneNumber = user.PhoneNumber,
            Address = user.Address,
            ICNumber = user.ICNumber,
            DateOfBirth = user.DateOfBirth,
            Gender = user.Gender,
            Role = role
        };

        if (role == "Doctor")
        {
            viewModel.DoctorInfo = await _context.Doctors
                .FirstOrDefaultAsync(d => d.UserId == userId, cancellationToken);
        }
        else if (role == "Patient")
        {
            viewModel.PatientInfo = await _context.Patients
                .FirstOrDefaultAsync(p => p.UserId == userId, cancellationToken);

            if (viewModel.PatientInfo != null)
            {
                viewModel.Appointments = await _context.Appointments
                    .Include(a => a.Doctor)
                        .ThenInclude(d => d.User)
                    .Where(a => a.PatientId == viewModel.PatientInfo.Id
                        && (a.Status == "Completed" || a.Status == "Confirmed"))
                    .OrderByDescending(a => a.AppointmentDate)
                    .ToListAsync(cancellationToken);
            }
        }

        return viewModel;
    }

    public async Task<ProfileUpdateResult> UpdateUserProfileAsync(
        UpdateUserProfileRequest request,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(request.UserId);
        if (user == null)
        {
            return ProfileUpdateResult.NotFound();
        }

        user.FirstName = request.FirstName;
        user.LastName = request.LastName;
        user.PhoneNumber = request.PhoneNumber;
        user.Address = request.Address;

        var updateResult = await _userManager.UpdateAsync(user);
        if (!updateResult.Succeeded)
        {
            return ProfileUpdateResult.Failed(updateResult.Errors.Select(e => e.Description));
        }

        if (request.Role == "Doctor" && request.DoctorInfo != null)
        {
            var doctor = await _context.Doctors
                .FirstOrDefaultAsync(d => d.UserId == request.UserId, cancellationToken);

            if (doctor != null)
            {
                doctor.Specialization = request.DoctorInfo.Specialization;
                doctor.YearsOfExperience = request.DoctorInfo.YearsOfExperience;
                doctor.ConsultationFee = request.DoctorInfo.ConsultationFee;
                doctor.LicenseNumber = request.DoctorInfo.LicenseNumber;
                doctor.Department = request.DoctorInfo.Department;
            }
        }
        else if (request.Role == "Patient" && request.PatientInfo != null)
        {
            var patient = await _context.Patients
                .FirstOrDefaultAsync(p => p.UserId == request.UserId, cancellationToken);

            if (patient != null)
            {
                patient.EmergencyContactName = request.PatientInfo.EmergencyContactName;
                patient.EmergencyContactPhone = request.PatientInfo.EmergencyContactPhone;
                patient.EmergencyContactRelationship = request.PatientInfo.EmergencyContactRelationship;
            }
        }

        await _context.SaveChangesAsync(cancellationToken);
        return ProfileUpdateResult.Succeeded();
    }

    public async Task<PasswordChangeResult> ChangePasswordAsync(
        string userId,
        string currentPassword,
        string newPassword,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return PasswordChangeResult.NotFound();
        }

        var result = await _userManager.ChangePasswordAsync(user, currentPassword, newPassword);
        if (!result.Succeeded)
        {
            return PasswordChangeResult.Failed(result.Errors.Select(e => e.Description));
        }

        return PasswordChangeResult.Succeeded();
    }
}
