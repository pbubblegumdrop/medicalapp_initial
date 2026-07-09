using medicalapp.Data;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;

namespace medicalapp.Services;

public class DoctorService : IDoctorService
{
    private static readonly string[] SensitiveKeywords =
    {
        "HIV", "AIDS", "Psych", "Mental", "Depression", "Anxiety", "Schizophrenia"
    };

    private readonly ApplicationDbContext _context;
    private readonly UserManager<ApplicationUser> _userManager;

    public DoctorService(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
    {
        _context = context;
        _userManager = userManager;
    }

    public async Task<DoctorLookupResult> GetDoctorContextAsync(
        string userId,
        CancellationToken cancellationToken = default)
    {
        var user = await _userManager.FindByIdAsync(userId);
        if (user == null)
        {
            return DoctorLookupResult.MissingUser();
        }

        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == userId, cancellationToken);
        if (doctor == null)
        {
            return DoctorLookupResult.MissingDoctor(user);
        }

        return DoctorLookupResult.Found(user, doctor);
    }

    public async Task<DoctorDashboardData> GetDashboardAsync(
        int doctorId,
        string doctorDisplayName,
        string specialization,
        CancellationToken cancellationToken = default)
    {
        var today = DateTime.Today;

        var pendingReferrals = await _context.Referrals
            .CountAsync(r => r.ToDoctorId == doctorId && r.Status == "Pending", cancellationToken);

        var viewModel = new DoctorDashboardViewModel
        {
            DoctorId = doctorId,
            DoctorName = doctorDisplayName,
            Specialization = specialization,
            TodayAppointments = await _context.Appointments
                .Include(a => a.Patient)
                    .ThenInclude(p => p.User)
                .Where(a => a.DoctorId == doctorId && a.AppointmentDate.Date == today)
                .OrderBy(a => a.AppointmentDate)
                .ThenBy(a => a.StartTime)
                .ToListAsync(cancellationToken),
            PendingAppointments = await _context.Appointments
                .Include(a => a.Patient)
                    .ThenInclude(p => p.User)
                .Where(a => a.DoctorId == doctorId && a.Status == "Pending")
                .OrderBy(a => a.AppointmentDate)
                .ToListAsync(cancellationToken),
            TotalPatients = await _context.Appointments
                .Where(a => a.DoctorId == doctorId && a.Status == "Completed")
                .Select(a => a.PatientId)
                .Distinct()
                .CountAsync(cancellationToken),
            TodayCount = await _context.Appointments
                .CountAsync(a => a.DoctorId == doctorId && a.AppointmentDate.Date == today && a.Status != "Cancelled", cancellationToken),
            PendingCount = await _context.Appointments
                .CountAsync(a => a.DoctorId == doctorId && a.Status == "Pending", cancellationToken),
            PendingReportRequests = await _context.MedicalReportRequests
                .CountAsync(r => r.DoctorId == doctorId && r.Status == "Pending", cancellationToken)
        };

        return new DoctorDashboardData
        {
            ViewModel = viewModel,
            PendingReferrals = pendingReferrals
        };
    }

    public async Task<PatientMedicalRecordViewModel?> GetPatientHistoryAsync(
        int doctorId,
        int patientId,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .Include(p => p.User)
            .Include(p => p.Appointments)
                .ThenInclude(a => a.Doctor)
                    .ThenInclude(d => d.User)
            .Include(p => p.Prescriptions)
                .ThenInclude(r => r.Doctor)
                    .ThenInclude(d => d.User)
            .Include(p => p.MedicalRecords)
            .FirstOrDefaultAsync(p => p.Id == patientId, cancellationToken);

        if (patient == null)
        {
            return null;
        }

        var hasActiveReferral = await _context.Referrals.AnyAsync(
            r => r.PatientId == patientId && r.ToDoctorId == doctorId && r.Status == "Accepted",
            cancellationToken);

        var filteredAppointments = FilterAppointmentsForAccess(patient.Appointments, doctorId, hasActiveReferral);
        var filteredRecords = FilterMedicalRecordsForAccess(patient.MedicalRecords, hasActiveReferral);

        var viewModel = new PatientMedicalRecordViewModel
        {
            Patient = patient,
            User = patient.User,
            Appointments = filteredAppointments,
            Prescriptions = patient.Prescriptions.OrderByDescending(r => r.PrescribedDate).ToList(),
            MedicalRecords = filteredRecords,
            TotalVisits = patient.Appointments.Count(a => a.Status == "Completed"),
            ActivePrescriptions = patient.Prescriptions.Count(r => r.Status == "Active"),
            LastVisitDate = patient.Appointments
                .Where(a => a.Status == "Completed")
                .OrderByDescending(a => a.AppointmentDate)
                .Select(a => a.AppointmentDate.ToString("dd MMM yyyy"))
                .FirstOrDefault() ?? "No visits yet",
            HasActiveReferral = hasActiveReferral,
            IsWritingDoctor = patient.Appointments.Any(a => a.DoctorId == doctorId)
        };

        MaskPrivateNotes(viewModel.Appointments, doctorId);
        return viewModel;
    }

    public async Task<DoctorAppointmentResult> UpdateClinicalNotesAsync(
        UpdateClinicalNotesRequest request,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .Include(a => a.Patient)
            .FirstOrDefaultAsync(a => a.Id == request.AppointmentId && a.DoctorId == request.DoctorId, cancellationToken);

        if (appointment == null)
        {
            return DoctorAppointmentResult.AppointmentNotFound();
        }

        appointment.Diagnosis = request.Diagnosis;
        appointment.TreatmentPlan = request.TreatmentPlan;
        appointment.ClinicalNotes = request.ClinicalNotes;
        appointment.PrivateNotes = request.PrivateNotes;
        appointment.UpdatedAt = DateTime.Now;
        appointment.UpdatedBy = request.UpdatedByUserId;

        if (appointment.Patient != null)
        {
            appointment.Patient.BloodType = request.BloodType;
            appointment.Patient.ChronicConditions = request.ChronicConditions;
            appointment.Patient.Allergies = request.Allergies;
            appointment.Patient.Conditions = request.Conditions;
            appointment.Patient.SpecialNotes = request.SpecialNotes;
        }

        ApplyDiagnosisClassification(appointment, request.Diagnosis);
        ApplyNcdRiskFlag(appointment.Patient, request.Diagnosis);

        if (request.MedicalFile != null && request.MedicalFile.Length > 0)
        {
            await SaveMedicalRecordAsync(appointment, request, cancellationToken);
        }

        if (request.PrivateFile != null && request.PrivateFile.Length > 0)
        {
            await SavePrivateFileAsync(appointment, request.PrivateFile, cancellationToken);
        }

        await _context.SaveChangesAsync(cancellationToken);
        return DoctorAppointmentResult.Succeeded();
    }

    public async Task<Appointment?> GetPrescribeAppointmentAsync(
        int doctorId,
        int appointmentId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Appointments
            .Include(a => a.Patient)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctorId, cancellationToken);
    }

    public async Task<DoctorMutationResult> CreatePrescriptionAsync(
        CreatePrescriptionRequest request,
        CancellationToken cancellationToken = default)
    {
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == request.AppointmentId && a.DoctorId == request.DoctorId, cancellationToken);

        if (appointment == null)
        {
            return DoctorMutationResult.NotFoundResult();
        }

        _context.Prescriptions.Add(new Prescription
        {
            PatientId = appointment.PatientId,
            DoctorId = request.DoctorId,
            AppointmentId = request.AppointmentId,
            MedicationName = request.MedicationName,
            Dosage = request.Dosage,
            Frequency = request.Frequency,
            Duration = request.Duration,
            Quantity = request.Quantity,
            Instructions = request.Instructions,
            IsRefillable = request.IsRefillable,
            RefillCount = request.IsRefillable ? 1 : 0,
            PrescribedDate = DateTime.Now,
            Status = "Active"
        });

        await _context.SaveChangesAsync(cancellationToken);
        return DoctorMutationResult.Succeeded();
    }

    public async Task<ConsentRequestResult> RequestReferralConsentAsync(
        int referralId,
        CancellationToken cancellationToken = default)
    {
        var referral = await _context.Referrals
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(r => r.Id == referralId, cancellationToken);

        if (referral == null)
        {
            return ConsentRequestResult.ReferralNotFound();
        }

        var patientName = $"{referral.Patient.User.FirstName} {referral.Patient.User.LastName}";
        return ConsentRequestResult.Succeeded(patientName);
    }

    public async Task<List<MedicalReportRequest>> GetReportRequestsAsync(
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        return await _context.MedicalReportRequests
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .Where(r => r.DoctorId == doctorId)
            .OrderByDescending(r => r.RequestDate)
            .ToListAsync(cancellationToken);
    }

    public async Task<GenerateReportViewModel?> BuildGenerateReportViewModelAsync(
        int doctorId,
        int requestId,
        string doctorDisplayName,
        CancellationToken cancellationToken = default)
    {
        var request = await _context.MedicalReportRequests
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);

        if (request == null || request.DoctorId != doctorId)
        {
            return null;
        }

        var appointments = await _context.Appointments
            .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
            .Where(a => a.PatientId == request.PatientId && a.Status == "Completed")
            .OrderByDescending(a => a.AppointmentDate)
            .ToListAsync(cancellationToken);

        var prescriptions = await _context.Prescriptions
            .Include(p => p.Doctor)
                .ThenInclude(d => d.User)
            .Where(p => p.PatientId == request.PatientId)
            .OrderByDescending(p => p.PrescribedDate)
            .ToListAsync(cancellationToken);

        MaskPrivateNotes(appointments, doctorId);

        return new GenerateReportViewModel
        {
            Request = request,
            Patient = request.Patient,
            Appointments = appointments,
            Prescriptions = prescriptions,
            DoctorName = doctorDisplayName,
            GeneratedDate = DateTime.Now
        };
    }

    public async Task<DoctorMutationResult> ApproveReportRequestAsync(
        int requestId,
        int doctorId,
        string approvedBy,
        string reportContent,
        string summary,
        CancellationToken cancellationToken = default)
    {
        var request = await _context.MedicalReportRequests.FindAsync([requestId], cancellationToken);
        if (request == null)
        {
            return DoctorMutationResult.NotFoundResult();
        }

        if (request.DoctorId != doctorId)
        {
            return DoctorMutationResult.ForbiddenResult();
        }

        if (request.Status != "Pending")
        {
            return DoctorMutationResult.ForbiddenResult();
        }

        request.Status = "Approved";
        request.ResponseDate = DateTime.Now;
        request.ApprovedBy = approvedBy;
        request.ReportContent = reportContent;
        request.ReportSummary = summary;

        await _context.SaveChangesAsync(cancellationToken);
        return DoctorMutationResult.Succeeded();
    }

    public async Task<RejectReportRequestViewModel?> GetRejectReportViewModelAsync(
        int requestId,
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        var request = await _context.MedicalReportRequests
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(r => r.Id == requestId, cancellationToken);

        if (request == null || request.DoctorId != doctorId)
        {
            return null;
        }

        return new RejectReportRequestViewModel
        {
            RequestId = request.Id,
            PatientName = $"{request.Patient.User.FirstName} {request.Patient.User.LastName}",
            Reason = request.Reason
        };
    }

    public async Task<DoctorMutationResult> RejectReportRequestAsync(
        int requestId,
        int doctorId,
        string approvedBy,
        string rejectionReason,
        CancellationToken cancellationToken = default)
    {
        var request = await _context.MedicalReportRequests.FindAsync([requestId], cancellationToken);
        if (request == null)
        {
            return DoctorMutationResult.NotFoundResult();
        }

        if (request.DoctorId != doctorId)
        {
            return DoctorMutationResult.ForbiddenResult();
        }

        if (request.Status != "Pending")
        {
            return DoctorMutationResult.ForbiddenResult();
        }

        request.Status = "Rejected";
        request.ResponseDate = DateTime.Now;
        request.ApprovedBy = approvedBy;
        request.RejectionReason = rejectionReason ?? "No reason provided.";

        await _context.SaveChangesAsync(cancellationToken);
        return DoctorMutationResult.Succeeded();
    }

    public async Task<CreateReferralViewModel?> BuildCreateReferralViewModelAsync(
        int fromDoctorId,
        int patientId,
        CancellationToken cancellationToken = default)
    {
        var patient = await _context.Patients
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == patientId, cancellationToken);

        if (patient == null)
        {
            return null;
        }

        return new CreateReferralViewModel
        {
            PatientId = patient.Id,
            PatientName = $"{patient.User.FirstName} {patient.User.LastName}",
            FromDoctorId = fromDoctorId,
            Doctors = await GetReferralDoctorOptionsAsync(fromDoctorId, cancellationToken)
        };
    }

    public async Task<List<SelectListItem>> GetReferralDoctorOptionsAsync(
        int fromDoctorId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Doctors
            .Include(d => d.User)
            .Where(d => d.Id != fromDoctorId && d.IsVerified)
            .Select(d => new SelectListItem
            {
                Value = d.Id.ToString(),
                Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization}"
            })
            .ToListAsync(cancellationToken);
    }

    public async Task<ReferralCreationResult> CreateReferralAsync(
        CreateReferralRequest request,
        CancellationToken cancellationToken = default)
    {
        var referral = new Referral
        {
            PatientId = request.PatientId,
            FromDoctorId = request.FromDoctorId,
            ToDoctorId = request.ToDoctorId,
            Reason = request.Reason,
            Status = "Pending",
            CreatedAt = DateTime.Now,
            Notes = request.Notes,
            RequiresConsent = request.RequireConsent
        };

        _context.Referrals.Add(referral);
        await _context.SaveChangesAsync(cancellationToken);

        if (request.RequireConsent)
        {
            var consent = new PatientConsent
            {
                PatientId = request.PatientId,
                ReferralId = referral.Id,
                ConsentType = "Referral",
                Status = "Pending",
                CreatedAt = DateTime.Now
            };
            _context.PatientConsents.Add(consent);
            await _context.SaveChangesAsync(cancellationToken);

            referral.PatientConsentId = consent.Id;
            await _context.SaveChangesAsync(cancellationToken);
        }

        return ReferralCreationResult.Succeeded(request.PatientId);
    }

    public async Task<List<Referral>> GetIncomingReferralsAsync(
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Referrals
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .Include(r => r.FromDoctor)
                .ThenInclude(d => d.User)
            .Where(r => r.ToDoctorId == doctorId)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync(cancellationToken);
    }

    public async Task<DoctorMutationResult> AcceptReferralAsync(
        int referralId,
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        var referral = await _context.Referrals
            .FirstOrDefaultAsync(r => r.Id == referralId && r.ToDoctorId == doctorId, cancellationToken);

        if (referral == null)
        {
            return DoctorMutationResult.NotFoundResult();
        }

        referral.Status = "Accepted";
        referral.ResponseAt = DateTime.Now;

        await _context.SaveChangesAsync(cancellationToken);
        return DoctorMutationResult.Succeeded();
    }

    public async Task<DoctorMutationResult> RejectReferralAsync(
        int referralId,
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        var referral = await _context.Referrals
            .FirstOrDefaultAsync(r => r.Id == referralId && r.ToDoctorId == doctorId, cancellationToken);

        if (referral == null)
        {
            return DoctorMutationResult.NotFoundResult();
        }

        referral.Status = "Rejected";
        referral.ResponseAt = DateTime.Now;

        await _context.SaveChangesAsync(cancellationToken);
        return DoctorMutationResult.Succeeded();
    }

    public async Task<List<Patient>> GetMyPatientsAsync(
        int doctorId,
        CancellationToken cancellationToken = default)
    {
        return await _context.Patients
            .Include(p => p.User)
            .Include(p => p.Appointments)
            .Where(p => p.Appointments.Any(a => a.DoctorId == doctorId))
            .OrderBy(p => p.User.FirstName)
            .ToListAsync(cancellationToken);
    }

    private static List<Appointment> FilterAppointmentsForAccess(
        IEnumerable<Appointment> appointments,
        int doctorId,
        bool hasActiveReferral)
    {
        var filtered = new List<Appointment>();

        foreach (var appt in appointments.OrderByDescending(a => a.AppointmentDate))
        {
            var isWritingDoctor = appt.DoctorId == doctorId;

            if (appt.IsSensitive)
            {
                if (isWritingDoctor)
                {
                    filtered.Add(appt);
                }
            }
            else if (appt.IsReferralOnly)
            {
                if (hasActiveReferral || isWritingDoctor)
                {
                    filtered.Add(appt);
                }
            }
            else
            {
                filtered.Add(appt);
            }
        }

        return filtered;
    }

    private static List<MedicalRecord> FilterMedicalRecordsForAccess(
        IEnumerable<MedicalRecord> records,
        bool hasActiveReferral)
    {
        var filtered = new List<MedicalRecord>();

        foreach (var record in records.OrderByDescending(m => m.RecordDate))
        {
            if (record.IsReferralOnly)
            {
                if (hasActiveReferral)
                {
                    filtered.Add(record);
                }
            }
            else
            {
                filtered.Add(record);
            }
        }

        return filtered;
    }

    private static void MaskPrivateNotes(IEnumerable<Appointment> appointments, int doctorId)
    {
        foreach (var appt in appointments)
        {
            if (appt.DoctorId != doctorId)
            {
                appt.PrivateNotes = null;
            }
        }
    }

    private static void ApplyDiagnosisClassification(Appointment appointment, string diagnosis)
    {
        if (SensitiveKeywords.Any(keyword => diagnosis.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
        {
            appointment.IsSensitive = true;
            appointment.IsReferralOnly = true;
            return;
        }

        if (diagnosis.Contains("ADHD", StringComparison.OrdinalIgnoreCase) ||
            diagnosis.Contains("X-Ray", StringComparison.OrdinalIgnoreCase) ||
            diagnosis.Contains("MRI", StringComparison.OrdinalIgnoreCase) ||
            diagnosis.Contains("Blood Test", StringComparison.OrdinalIgnoreCase) ||
            diagnosis.Contains("Lab Result", StringComparison.OrdinalIgnoreCase))
        {
            appointment.IsReferralOnly = true;
        }
    }

    private static void ApplyNcdRiskFlag(Patient? patient, string diagnosis)
    {
        if (patient == null)
        {
            return;
        }

        var isHighRisk =
            diagnosis.Contains("Diabetes", StringComparison.OrdinalIgnoreCase) ||
            diagnosis.Contains("Type 2", StringComparison.OrdinalIgnoreCase) ||
            diagnosis.Contains("Hypertension", StringComparison.OrdinalIgnoreCase) ||
            diagnosis.Contains("High Blood Pressure", StringComparison.OrdinalIgnoreCase);

        if (isHighRisk)
        {
            patient.IsHighRiskNCD = true;
        }
    }

    private async Task SaveMedicalRecordAsync(
        Appointment appointment,
        UpdateClinicalNotesRequest request,
        CancellationToken cancellationToken)
    {
        var fileName = $"{Guid.NewGuid()}_{request.MedicalFile!.FileName}";
        var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads", fileName);

        await using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await request.MedicalFile.CopyToAsync(stream, cancellationToken);
        }

        _context.MedicalRecords.Add(new MedicalRecord
        {
            PatientId = appointment.PatientId,
            DoctorId = request.DoctorId,
            AppointmentId = appointment.Id,
            RecordType = request.RecordType ?? "Other",
            Title = request.RecordTitle ?? request.MedicalFile.FileName,
            Description = $"Uploaded by {request.DoctorDisplayName}",
            FileName = request.MedicalFile.FileName,
            FileUrl = $"/uploads/{fileName}",
            FileSize = $"{request.MedicalFile.Length / 1024} KB",
            RecordDate = DateTime.Now,
            UploadedAt = DateTime.Now,
            UploadedBy = request.UpdatedByUserId,
            Status = "Active",
            IsConfidential = false
        });
    }

    private static async Task SavePrivateFileAsync(
        Appointment appointment,
        IFormFile privateFile,
        CancellationToken cancellationToken)
    {
        var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "private");
        Directory.CreateDirectory(uploadsFolder);

        var fileName = $"{Guid.NewGuid()}_{privateFile.FileName}";
        var filePath = Path.Combine(uploadsFolder, fileName);

        await using (var stream = new FileStream(filePath, FileMode.Create))
        {
            await privateFile.CopyToAsync(stream, cancellationToken);
        }

        appointment.PrivateFileUrl = $"/uploads/private/{fileName}";
        appointment.PrivateFileName = privateFile.FileName;
    }
}
