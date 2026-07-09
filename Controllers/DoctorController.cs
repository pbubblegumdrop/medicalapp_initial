using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using medicalapp.Data;
using medicalapp.Models;
using medicalapp.Models.ViewModels;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace medicalapp.Controllers
{
    [Authorize(Roles = "Doctor")]
    public class DoctorController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public DoctorController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: Doctor Dashboard
        public async Task<IActionResult> Dashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            if (user == null)
            {
                return RedirectToAction("Login", "Account");
            }
            var doctor = await _context.Doctors
                .Include(d => d.User)
                .FirstOrDefaultAsync(d => d.UserId == user.Id);

            if (doctor == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var pendingReferrals = await _context.Referrals
                .CountAsync(r => r.ToDoctorId == doctor.Id && r.Status == "Pending");

            ViewBag.PendingReferrals = pendingReferrals;

            var today = DateTime.Today;
            var viewModel = new DoctorDashboardViewModel
            {
                DoctorId = doctor.Id,
                DoctorName = $"Dr. {user.FirstName} {user.LastName}",
                Specialization = doctor.Specialization,
                TodayAppointments = await _context.Appointments
                    .Include(a => a.Patient)
                    .ThenInclude(p => p.User)
                    .Where(a => a.DoctorId == doctor.Id && a.AppointmentDate.Date == today)
                    .OrderBy(a => a.AppointmentDate)
                    .ThenBy(a => a.StartTime)
                    .ToListAsync(),
                PendingAppointments = await _context.Appointments
                    .Include(a => a.Patient)
                    .ThenInclude(p => p.User)
                    .Where(a => a.DoctorId == doctor.Id && a.Status == "Pending")
                    .OrderBy(a => a.AppointmentDate)
                    .ToListAsync(),
                TotalPatients = await _context.Appointments
                    .Where(a => a.DoctorId == doctor.Id && a.Status == "Completed")
                    .Select(a => a.PatientId)
                    .Distinct()
                    .CountAsync(),
                TodayCount = await _context.Appointments
                    .CountAsync(a => a.DoctorId == doctor.Id && a.AppointmentDate.Date == today && a.Status != "Cancelled"),
                PendingCount = await _context.Appointments
                    .CountAsync(a => a.DoctorId == doctor.Id && a.Status == "Pending")
            };

            return View(viewModel);
        }

        // GET: My Appointments
        public async Task<IActionResult> Appointments(string status = "all")
        {
            var user = await _userManager.GetUserAsync(User);
            var doctor = await _context.Doctors
                .FirstOrDefaultAsync(d => d.UserId == user.Id);

            if (doctor == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var query = _context.Appointments
                .Include(a => a.Patient)
                .ThenInclude(p => p.User)
                .Where(a => a.DoctorId == doctor.Id);

            if (status != "all")
            {
                query = query.Where(a => a.Status.ToLower() == status.ToLower());
            }

            var appointments = await query
                .OrderByDescending(a => a.AppointmentDate)
                .ThenBy(a => a.StartTime)
                .ToListAsync();

            ViewBag.CurrentStatus = status;
            return View(appointments);
        }

        // GET: Appointment Details
        public async Task<IActionResult> AppointmentDetails(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            var doctor = await _context.Doctors
                .FirstOrDefaultAsync(d => d.UserId == user.Id);

            if (doctor == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var appointment = await _context.Appointments
                .Include(a => a.Patient)
                .ThenInclude(p => p.User)
                .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
                .Include(a => a.Prescriptions)  // ← ADD THIS LINE
                .FirstOrDefaultAsync(a => a.Id == id && a.DoctorId == doctor.Id);

            if (appointment == null)
            {
                return NotFound();
            }

            return View(appointment);
        }
        // POST: Accept Appointment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> AcceptAppointment(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            var doctor = await _context.Doctors
                .FirstOrDefaultAsync(d => d.UserId == user.Id);

            if (doctor == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a => a.Id == id && a.DoctorId == doctor.Id);

            if (appointment == null)
            {
                return NotFound();
            }

            appointment.Status = "Confirmed";
            appointment.UpdatedAt = DateTime.Now;
            appointment.UpdatedBy = user.Id;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Appointment confirmed successfully!";
            return RedirectToAction("AppointmentDetails", new { id = id });
        }

        // POST: Reject Appointment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RejectAppointment(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            var doctor = await _context.Doctors
                .FirstOrDefaultAsync(d => d.UserId == user.Id);

            if (doctor == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a => a.Id == id && a.DoctorId == doctor.Id);

            if (appointment == null)
            {
                return NotFound();
            }

            appointment.Status = "Cancelled";
            appointment.UpdatedAt = DateTime.Now;
            appointment.UpdatedBy = user.Id;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Appointment rejected.";
            return RedirectToAction("AppointmentDetails", new { id = id });
        }

        // GET: Patient History (Full EMR View with Security Levels)
        public async Task<IActionResult> PatientHistory(int patientId)
        {
            var user = await _userManager.GetUserAsync(User);
            var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
            
            if (doctor == null)
            {
                return RedirectToAction("Index", "Home");
            }

            // Load the patient with all related data
            var patient = await _context.Patients
                .Include(p => p.User)
                .Include(p => p.Appointments)
                    .ThenInclude(a => a.Doctor)
                    .ThenInclude(d => d.User)
                .Include(p => p.Prescriptions)
                    .ThenInclude(r => r.Doctor)
                    .ThenInclude(d => d.User)
                .Include(p => p.MedicalRecords)
                .FirstOrDefaultAsync(p => p.Id == patientId);

            if (patient == null)
            {
                return NotFound();
            }

            // =============================================
            // LEVEL 1: Always Visible (Diabetes, Hypertension)
            // =============================================
            // This data is already in the Patient model.
            // We don't need to hide it.

            // =============================================
            // LEVEL 2: Check for Active Referral
            // =============================================
            bool hasActiveReferral = await _context.Referrals
                .AnyAsync(r => r.PatientId == patientId 
                            && r.ToDoctorId == doctor.Id 
                            && r.Status == "Accepted");

            // =============================================
            // LEVEL 3: Check if this doctor wrote the note
            // =============================================
            // For Level 3 data, we need to check if the doctor is the one who wrote it

            // Filter Appointments based on access levels
            var filteredAppointments = new List<Appointment>();

            foreach (var appt in patient.Appointments.OrderByDescending(a => a.AppointmentDate))
            {
                bool isWritingDoctor = appt.DoctorId == doctor.Id;

                // Level 3 (HIV, Psych): Only the writing doctor can see it
                if (appt.IsSensitive)
                {
                    if (isWritingDoctor)
                    {
                        filteredAppointments.Add(appt); // Show to writing doctor
                    }
                    // If not the writing doctor, DO NOT add it (it's hidden)
                }
                // Level 2 (ADHD, X-Rays): Requires active referral
                else if (appt.IsReferralOnly)
                {
                    if (hasActiveReferral || isWritingDoctor)
                    {
                        filteredAppointments.Add(appt); // Show if referred or writing doctor
                    }
                }
                // Level 1 (Diabetes, Hypertension): Always visible
                else
                {
                    filteredAppointments.Add(appt);
                }
            }

            // Filter Medical Records (X-Rays, Lab Results) - Level 2
            var filteredRecords = new List<MedicalRecord>();

            foreach (var record in patient.MedicalRecords.OrderByDescending(m => m.RecordDate))
            {
                if (record.IsReferralOnly)
                {
                    if (hasActiveReferral)
                    {
                        filteredRecords.Add(record);
                    }
                }
                else
                {
                    filteredRecords.Add(record); // Always visible
                }
            }

            // Build the ViewModel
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
                // Add these for the view
                HasActiveReferral = hasActiveReferral,
                IsWritingDoctor = patient.Appointments.Any(a => a.DoctorId == doctor.Id)
            };

            foreach (var appt in viewModel.Appointments)
            {
                if (appt.DoctorId != doctor.Id)
                {
                    appt.PrivateNotes = null; // Only the writing doctor can see Level 4 data
                }
            }


            // Pass the access level to the view
            ViewBag.HasActiveReferral = hasActiveReferral;

            return View(viewModel);
        }
        // GET: Complete Appointment (mark as completed)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CompleteAppointment(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            var doctor = await _context.Doctors
                .FirstOrDefaultAsync(d => d.UserId == user.Id);

            if (doctor == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a => a.Id == id && a.DoctorId == doctor.Id);

            if (appointment == null)
            {
                return NotFound();
            }

            appointment.Status = "Completed";
            appointment.UpdatedAt = DateTime.Now;
            appointment.UpdatedBy = user.Id;


        // ✅ NEW: Auto-generate invoice if one doesn't already exist
            var existingInvoice = await _context.Invoices
                .FirstOrDefaultAsync(i => i.AppointmentId == appointment.Id);

            if (existingInvoice == null)
            {
                var invoiceCount = await _context.Invoices.CountAsync() + 1;
                var invoiceNumber = $"INV-{DateTime.Now.Year}-{invoiceCount.ToString("D4")}";

                var invoice = new Invoice
                {
                    AppointmentId = appointment.Id,
                    PatientId = appointment.PatientId,
                    InvoiceNumber = invoiceNumber,
                    IssueDate = DateTime.Now,
                    DueDate = DateTime.Now.AddDays(14),
                    SubTotal = appointment.ConsultationFee,
                    TaxAmount = appointment.TaxAmount,
                    TotalAmount = appointment.TotalAmount,
                    Status = "Unpaid",
                    CreatedAt = DateTime.Now,
                    CreatedBy = user.Id,
                    Notes = $"Consultation with Dr. {doctor.User.FirstName} {doctor.User.LastName}"
                };

                _context.Invoices.Add(invoice);
            }


            await _context.SaveChangesAsync();

            TempData["Success"] = "Appointment marked as completed.";
            return RedirectToAction("AppointmentDetails", new { id = id });
        }

        // [HttpPost]
        // [ValidateAntiForgeryToken]
        // public async Task<IActionResult> UpdateClinicalNotes(int id, string diagnosis, string treatmentPlan, string clinicalNotes, string privateNotes)
        // {
        //     var user = await _userManager.GetUserAsync(User);
        //     var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);

        //     if (doctor == null)
        //     {
        //         return RedirectToAction("Index", "Home");
        //     }

        //     // ✅ FIX: Include Patient when loading the appointment
        //     var appointment = await _context.Appointments
        //         .Include(a => a.Patient) // ← THIS IS THE CRITICAL FIX
        //         .FirstOrDefaultAsync(a => a.Id == id && a.DoctorId == doctor.Id);

        //     if (appointment == null)
        //     {
        //         return NotFound();
        //     }

        //     // Update clinical notes
        //     appointment.Diagnosis = diagnosis ?? string.Empty;
        //     appointment.TreatmentPlan = treatmentPlan ?? string.Empty;
        //     appointment.ClinicalNotes = clinicalNotes ?? string.Empty;
        //     appointment.PrivateNotes = privateNotes ?? string.Empty;
        //     appointment.UpdatedAt = DateTime.Now;
        //     appointment.UpdatedBy = user.Id;

        //     // Mark Level 2 and Level 3 data
        //     var sensitiveKeywords = new[] { "HIV", "AIDS", "Psych", "Mental", "Depression", "Anxiety", "Schizophrenia" };
        //     if (sensitiveKeywords.Any(keyword => diagnosis.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
        //     {
        //         appointment.IsSensitive = true;
        //         appointment.IsReferralOnly = true;
        //     }
        //     else if (diagnosis.Contains("ADHD", StringComparison.OrdinalIgnoreCase) ||
        //             diagnosis.Contains("X-Ray", StringComparison.OrdinalIgnoreCase) ||
        //             diagnosis.Contains("MRI", StringComparison.OrdinalIgnoreCase) ||
        //             diagnosis.Contains("Blood Test", StringComparison.OrdinalIgnoreCase) ||
        //             diagnosis.Contains("Lab Result", StringComparison.OrdinalIgnoreCase))
        //     {
        //         appointment.IsReferralOnly = true;
        //     }

        //     // =============================================
        //     // ✅ NCD RISK DETECTION
        //     // =============================================
        //     // Now patient is NOT null because we included it
        //     var patient = appointment.Patient;
        //     bool isHighRisk = false;

        //     // Check for diabetes diagnosis
        //     if (diagnosis.Contains("Diabetes", StringComparison.OrdinalIgnoreCase) ||
        //         diagnosis.Contains("Type 2", StringComparison.OrdinalIgnoreCase))
        //     {
        //         isHighRisk = true;
        //         Console.WriteLine($"✅ High Risk detected: Diabetes");
        //     }

        //     // Check for hypertension / high blood pressure
        //     if (diagnosis.Contains("Hypertension", StringComparison.OrdinalIgnoreCase) ||
        //         diagnosis.Contains("High Blood Pressure", StringComparison.OrdinalIgnoreCase))
        //     {
        //         isHighRisk = true;
        //         Console.WriteLine($"✅ High Risk detected: Hypertension");
        //     }

        //     // If any condition is met, flag the patient as high-risk
        //     if (isHighRisk)
        //     {
        //         patient.IsHighRiskNCD = true;
        //         Console.WriteLine($"✅ Patient {patient.Id} flagged as high-risk");
        //     }
        //     else
        //     {
        //         Console.WriteLine($"❌ No high-risk condition detected");
        //     }

        //     await _context.SaveChangesAsync();

        //     TempData["Success"] = "Clinical notes saved successfully!";
        //     return RedirectToAction("AppointmentDetails", new { id = id });
        // }






        // [HttpPost]
        // [ValidateAntiForgeryToken]
        // public async Task<IActionResult> UpdateClinicalNotes(
        //     int id, 
        //     string diagnosis, 
        //     string treatmentPlan, 
        //     string clinicalNotes, 
        //     string privateNotes,
        //     string bloodType,
        //     string chronicConditions,
        //     string allergies,
        //     IFormFile medicalFile,
        //     string recordTitle,
        //     string recordType,
        //     bool isConfidential,
        //     IFormFile privateFile,
        //     string conditions,
        //     string specialNotes)
        // {
        //     var user = await _userManager.GetUserAsync(User);
        //     var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);

        //     if (doctor == null)
        //     {
        //         return RedirectToAction("Index", "Home");
        //     }

        //     var appointment = await _context.Appointments
        //         .Include(a => a.Patient) // ✅ Include Patient
        //         .FirstOrDefaultAsync(a => a.Id == id && a.DoctorId == doctor.Id);

        //     if (appointment == null)
        //     {
        //         return NotFound();
        //     }

        //     // Update clinical notes
        //     appointment.Diagnosis = diagnosis ?? string.Empty;
        //     appointment.TreatmentPlan = treatmentPlan ?? string.Empty;
        //     appointment.ClinicalNotes = clinicalNotes ?? string.Empty;
        //     appointment.PrivateNotes = privateNotes ?? string.Empty;
        //     appointment.UpdatedAt = DateTime.Now;
        //     appointment.UpdatedBy = user.Id;

        //     // ✅ Update Patient Medical Profile
        //     if (appointment.Patient != null)
        //     {
        //         appointment.Patient.BloodType = bloodType;
        //         appointment.Patient.ChronicConditions = chronicConditions;
        //         appointment.Patient.Allergies = allergies;
        //         appointment.Patient.Conditions = conditions;
        //         appointment.Patient.SpecialNotes = specialNotes;
        //     }

        //     // ✅ Save the uploaded file as a MedicalRecord
        //     if (medicalFile != null && medicalFile.Length > 0)
        //     {
        //         var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads");
        //         if (!Directory.Exists(uploadsFolder))
        //         {
        //             Directory.CreateDirectory(uploadsFolder);
        //         }

        //         var fileName = $"{Guid.NewGuid()}_{medicalFile.FileName}";
        //         var filePath = Path.Combine(uploadsFolder, fileName);

        //         using (var stream = new FileStream(filePath, FileMode.Create))
        //         {
        //             await medicalFile.CopyToAsync(stream);
        //         }

        //         var medicalRecord = new MedicalRecord
        //         {
        //             PatientId = appointment.PatientId,
        //             DoctorId = doctor.Id,
        //             AppointmentId = appointment.Id,
        //             RecordType = recordType ?? "Other",
        //             Title = recordTitle ?? medicalFile.FileName,
        //             Description = $"Uploaded by Dr. {user.FirstName} {user.LastName}",
        //             FileName = medicalFile.FileName,
        //             FileUrl = $"/uploads/{fileName}",
        //             FileSize = $"{medicalFile.Length / 1024} KB",
        //             RecordDate = DateTime.Now,
        //             UploadedAt = DateTime.Now,
        //             UploadedBy = user.Id,
        //             Status = "Active",
        //             IsConfidential = isConfidential
        //         };

        //         _context.MedicalRecords.Add(medicalRecord);
        //     }

        //     // ✅ Save private file (Level 4)
        //     if (privateFile != null && privateFile.Length > 0)
        //     {
        //         var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "private");
        //         if (!Directory.Exists(uploadsFolder))
        //         {
        //             Directory.CreateDirectory(uploadsFolder);
        //         }

        //         var fileName = $"{Guid.NewGuid()}_{privateFile.FileName}";
        //         var filePath = Path.Combine(uploadsFolder, fileName);

        //         using (var stream = new FileStream(filePath, FileMode.Create))
        //         {
        //             await privateFile.CopyToAsync(stream);
        //         }

        //         appointment.PrivateFileUrl = $"/uploads/private/{fileName}";
        //         appointment.PrivateFileName = privateFile.FileName;
        //     }

        //     // ✅ Mark Level 2 and Level 3 data
        //     var sensitiveKeywords = new[] { "HIV", "AIDS", "Psych", "Mental", "Depression", "Anxiety", "Schizophrenia" };
        //     if (sensitiveKeywords.Any(keyword => diagnosis.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
        //     {
        //         appointment.IsSensitive = true;
        //         appointment.IsReferralOnly = true;
        //     }
        //     else if (diagnosis.Contains("ADHD", StringComparison.OrdinalIgnoreCase) ||
        //             diagnosis.Contains("X-Ray", StringComparison.OrdinalIgnoreCase) ||
        //             diagnosis.Contains("MRI", StringComparison.OrdinalIgnoreCase) ||
        //             diagnosis.Contains("Blood Test", StringComparison.OrdinalIgnoreCase) ||
        //             diagnosis.Contains("Lab Result", StringComparison.OrdinalIgnoreCase))
        //     {
        //         appointment.IsReferralOnly = true;
        //     }

        //     // ✅ NCD Risk Detection
        //     var patient = appointment.Patient;
        //     bool isHighRisk = false;

        //     if (!string.IsNullOrEmpty(chronicConditions))
        //     {
        //         isHighRisk = true;
        //     }

        //     if (isHighRisk && patient != null)
        //     {
        //         patient.IsHighRiskNCD = true;
        //     }

        //     await _context.SaveChangesAsync();

        //     TempData["Success"] = "Clinical notes and patient profile updated successfully!";
        //     return RedirectToAction("AppointmentDetails", new { id = id });
        // }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateClinicalNotes(
        int id, 
        string diagnosis, 
        string treatmentPlan, 
        string clinicalNotes, 
        string privateNotes,
        string bloodType,               // ✅ NEW
        string chronicConditions,       // ✅ NEW
        string allergies,    
        IFormFile medicalFile,        // ✅ NEW
        string recordTitle,           // ✅ NEW
        string recordType,             // ✅ NEW
        bool isConfidential,
        IFormFile privateFile, //
        string conditions,      // ✅ NEW
        string specialNotes)   // ✅ NEW
        
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);

        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }

        var appointment = await _context.Appointments
            .Include(a => a.Patient) // ✅ Include Patient so we can update the profile
            .FirstOrDefaultAsync(a => a.Id == id && a.DoctorId == doctor.Id);

        if (appointment == null)
        {
            return NotFound();
        }

        // Update clinical notes
        appointment.Diagnosis = diagnosis ?? string.Empty;
        appointment.TreatmentPlan = treatmentPlan ?? string.Empty;
        appointment.ClinicalNotes = clinicalNotes ?? string.Empty;
        appointment.PrivateNotes = privateNotes ?? string.Empty;
        appointment.UpdatedAt = DateTime.Now;
        appointment.UpdatedBy = user.Id;

        // ✅ NEW: Update Patient Medical Profile
        if (appointment.Patient != null)
        {
            appointment.Patient.BloodType = bloodType;
            appointment.Patient.ChronicConditions = chronicConditions;
            appointment.Patient.Allergies = allergies;
            appointment.Patient.Conditions = conditions;          // ✅ NEW
            appointment.Patient.SpecialNotes = specialNotes;}

        // Mark Level 2 and Level 3 data
        var sensitiveKeywords = new[] { "HIV", "AIDS", "Psych", "Mental", "Depression", "Anxiety", "Schizophrenia" };
        if (sensitiveKeywords.Any(keyword => diagnosis.Contains(keyword, StringComparison.OrdinalIgnoreCase)))
        {
            appointment.IsSensitive = true;
            appointment.IsReferralOnly = true;
        }
        else if (diagnosis.Contains("ADHD", StringComparison.OrdinalIgnoreCase) ||
                diagnosis.Contains("X-Ray", StringComparison.OrdinalIgnoreCase) ||
                diagnosis.Contains("MRI", StringComparison.OrdinalIgnoreCase) ||
                diagnosis.Contains("Blood Test", StringComparison.OrdinalIgnoreCase) ||
                diagnosis.Contains("Lab Result", StringComparison.OrdinalIgnoreCase))
        {
            appointment.IsReferralOnly = true;
        }

        // NCD Risk Detection
        var patient = appointment.Patient;
        bool isHighRisk = false;

        if (diagnosis.Contains("Diabetes", StringComparison.OrdinalIgnoreCase) ||
            diagnosis.Contains("Type 2", StringComparison.OrdinalIgnoreCase))
        {
            isHighRisk = true;
        }

        if (diagnosis.Contains("Hypertension", StringComparison.OrdinalIgnoreCase) ||
            diagnosis.Contains("High Blood Pressure", StringComparison.OrdinalIgnoreCase))
        {
            isHighRisk = true;
        }

        if (isHighRisk && patient != null)
        {
            patient.IsHighRiskNCD = true;
        }


        if (medicalFile != null && medicalFile.Length > 0)
        {
            // For now, save locally (later move to S3)
            var fileName = $"{Guid.NewGuid()}_{medicalFile.FileName}";
            var filePath = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot/uploads", fileName);
            
            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await medicalFile.CopyToAsync(stream);
            }

            var medicalRecord = new MedicalRecord
            {
                PatientId = appointment.PatientId,
                DoctorId = doctor.Id,
                AppointmentId = appointment.Id,
                RecordType = recordType ?? "Other",
                Title = recordTitle ?? medicalFile.FileName,
                Description = $"Uploaded by Dr. {user.FirstName} {user.LastName}",
                FileName = medicalFile.FileName,
                FileUrl = $"/uploads/{fileName}",
                FileSize = $"{medicalFile.Length / 1024} KB",
                RecordDate = DateTime.Now,
                UploadedAt = DateTime.Now,
                UploadedBy = user.Id,
                Status = "Active",
                IsConfidential = false
            };

            _context.MedicalRecords.Add(medicalRecord);
        }


        if (privateFile != null && privateFile.Length > 0)
        {
            var uploadsFolder = Path.Combine(Directory.GetCurrentDirectory(), "wwwroot", "uploads", "private");
            if (!Directory.Exists(uploadsFolder))
            {
                Directory.CreateDirectory(uploadsFolder);
            }

            var fileName = $"{Guid.NewGuid()}_{privateFile.FileName}";
            var filePath = Path.Combine(uploadsFolder, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await privateFile.CopyToAsync(stream);
            }

            appointment.PrivateFileUrl = $"/uploads/private/{fileName}";
            appointment.PrivateFileName = privateFile.FileName;
        }


            await _context.SaveChangesAsync();

            TempData["Success"] = "Clinical notes and patient profile updated successfully!";
            return RedirectToAction("AppointmentDetails", new { id = id });
        }
    
    // =============================================
    // PRESCRIPTIONS
    // =============================================

    // GET: Prescribe
    public async Task<IActionResult> Prescribe(int appointmentId)
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return RedirectToAction("Login", "Account");
        }
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }
        
        var appointment = await _context.Appointments
            .Include(a => a.Patient)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctor.Id);
        
        if (appointment == null)
        {
            TempData["Error"] = "Prescription requires a valid appointment. The specified appointment was not found.";
            return RedirectToAction("Dashboard");
        }
        
        return View(appointment);
    }

    // POST: Create Prescription
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CreatePrescription(int appointmentId, string medicationName, string dosage, 
        string frequency, string duration, int quantity, string instructions, bool isRefillable)
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }
        
        var appointment = await _context.Appointments
            .FirstOrDefaultAsync(a => a.Id == appointmentId && a.DoctorId == doctor.Id);
        
        if (appointment == null)
        {
            TempData["Error"] = "Prescription requires a valid appointment. The specified appointment was not found.";
            return RedirectToAction("Dashboard");
        }
        
        var prescription = new Prescription
        {
            PatientId = appointment.PatientId,
            DoctorId = doctor.Id,
            AppointmentId = appointmentId,
            MedicationName = medicationName,
            Dosage = dosage,
            Frequency = frequency,
            Duration = duration,
            Quantity = quantity,
            Instructions = instructions ?? string.Empty,
            IsRefillable = isRefillable,
            RefillCount = isRefillable ? 1 : 0,
            PrescribedDate = DateTime.Now,
            Status = "Active"
        };
        
        _context.Prescriptions.Add(prescription);
        await _context.SaveChangesAsync();
        
        TempData["Success"] = "Prescription created successfully!";
        return RedirectToAction("AppointmentDetails", new { id = appointmentId });
    }

    [HttpPost]
    public async Task<IActionResult> RequestConsent(int referralId)
    {
        var referral = await _context.Referrals
            .Include(r => r.PatientConsent)
            .FirstOrDefaultAsync(r => r.Id == referralId);

        if (referral == null) return NotFound();

        // Simulate sending consent request to patient (email/SMS/portal)
        TempData["Success"] = $"Consent request sent to {referral.Patient.User.FirstName} {referral.Patient.User.LastName}.";

        return RedirectToAction("MyReferrals");
    }

    // GET: Report Requests (Doctor)
    public async Task<IActionResult> ReportRequests()
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }
        
        // Get requests for patients under this doctor
        var requests = await _context.MedicalReportRequests
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .Where(r => r.DoctorId == doctor.Id || r.DoctorId == null)
            .OrderByDescending(r => r.RequestDate)
            .ToListAsync();
        
        return View(requests);
    }

    // GET: Generate Report
    public async Task<IActionResult> GenerateReport(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }
        
        var request = await _context.MedicalReportRequests
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(r => r.Id == id);
        
        if (request == null)
        {
            return NotFound();
        }
        
        // Get patient's appointments and prescriptions for the report
        var appointments = await _context.Appointments
            .Include(a => a.Doctor)
                .ThenInclude(d => d.User)
            .Where(a => a.PatientId == request.PatientId && a.Status == "Completed")
            .OrderByDescending(a => a.AppointmentDate)
            .ToListAsync();
        
        var prescriptions = await _context.Prescriptions
            .Include(p => p.Doctor)
                .ThenInclude(d => d.User)
            .Where(p => p.PatientId == request.PatientId)
            .OrderByDescending(p => p.PrescribedDate)
            .ToListAsync();
        
        var viewModel = new GenerateReportViewModel
        {
            Request = request,
            Patient = request.Patient,
            Appointments = appointments,
            Prescriptions = prescriptions,
            DoctorName = $"Dr. {user.FirstName} {user.LastName}",
            GeneratedDate = DateTime.Now
        };

        // ✅ NEW: Hide PrivateNotes from other doctors
        foreach (var appt in viewModel.Appointments)
        {
            if (appt.DoctorId != doctor.Id)
            {
                appt.PrivateNotes = null; // Only the writing doctor can see Level 4 data
            }
        }

        // ❌ REMOVED: ViewBag.HasActiveReferral = hasActiveReferral;
        
        return View(viewModel);
    }

    // POST: Generate Report
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> GenerateReport(int id, string reportContent, string summary)
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }
        
        var request = await _context.MedicalReportRequests.FindAsync(id);
        if (request == null)
        {
            return NotFound();
        }
        
        request.Status = "Approved";
        request.ResponseDate = DateTime.Now;
        request.ApprovedBy = user.Id;
        request.ReportContent = reportContent;
        request.ReportSummary = summary;
        
        await _context.SaveChangesAsync();
        
        TempData["Success"] = "Medical report generated and sent to patient!";
        return RedirectToAction("ReportRequests");
    }

    // GET: Reject Report Request (shows the form)
    public async Task<IActionResult> RejectReportRequest(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }
        
        var request = await _context.MedicalReportRequests
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .FirstOrDefaultAsync(r => r.Id == id);
        
        if (request == null)
        {
            return NotFound();
        }
        
        var viewModel = new RejectReportRequestViewModel
        {
            RequestId = request.Id,
            PatientName = $"{request.Patient.User.FirstName} {request.Patient.User.LastName}",
            Reason = request.Reason
        };
        
        return View(viewModel);
    }

    // POST: Reject Report Request (processes the rejection)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectReportRequest(int id, string rejectionReason)
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }
        
        var request = await _context.MedicalReportRequests.FindAsync(id);
        if (request == null)
        {
            return NotFound();
        }
        
        request.Status = "Rejected";
        request.ResponseDate = DateTime.Now;
        request.ApprovedBy = user.Id;
        request.RejectionReason = rejectionReason ?? "No reason provided.";
        
        await _context.SaveChangesAsync();
        
        TempData["Success"] = "Report request rejected successfully.";
        return RedirectToAction("ReportRequests");
    }


    // =============================================
    // REFERRAL SYSTEM
    // =============================================

    // GET: Create Referral (Show the form)
    public async Task<IActionResult> CreateReferral(int patientId)
    {
        var user = await _userManager.GetUserAsync(User);
        var fromDoctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (fromDoctor == null)
        {
            return RedirectToAction("Index", "Home");
        }

        var patient = await _context.Patients
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == patientId);

        if (patient == null)
        {
            return NotFound();
        }

        // Get all other doctors (excluding the current doctor)
        var doctors = await _context.Doctors
            .Include(d => d.User)
            .Where(d => d.Id != fromDoctor.Id && d.IsVerified)
            .Select(d => new SelectListItem
            {
                Value = d.Id.ToString(),
                Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization}"
            })
            .ToListAsync();

        var viewModel = new CreateReferralViewModel
        {
            PatientId = patient.Id,
            PatientName = $"{patient.User.FirstName} {patient.User.LastName}",
            FromDoctorId = fromDoctor.Id,
            Doctors = doctors
        };

        return View(viewModel);
    }

        // POST: Create Referral
        [HttpPost]
        [ValidateAntiForgeryToken]
        [Route("Doctor/CreateReferral")]
        public async Task<IActionResult> CreateReferral(CreateReferralViewModel model, bool requireConsent = false)
        {
            try
            {
                Console.WriteLine("🔥🔥🔥 CREATE REFERRAL POST METHOD HIT 🔥🔥🔥");
                Console.WriteLine($"PatientId: {model.PatientId}");
                Console.WriteLine($"FromDoctorId: {model.FromDoctorId}");
                Console.WriteLine($"ToDoctorId: {model.ToDoctorId}");
                Console.WriteLine($"Reason: {model.Reason}");
                Console.WriteLine($"RequireConsent: {requireConsent}");

                if (!ModelState.IsValid)
                {
                    Console.WriteLine("❌ ModelState is INVALID!");
                    foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
                    {
                        Console.WriteLine($"Error: {error.ErrorMessage}");
                    }
                    // Repopulate dropdown and return view
                    var user = await _userManager.GetUserAsync(User);
                    var fromDoctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
                    if (fromDoctor != null)
                    {
                        var doctors = await _context.Doctors
                            .Include(d => d.User)
                            .Where(d => d.Id != fromDoctor.Id && d.IsVerified)
                            .Select(d => new SelectListItem
                            {
                                Value = d.Id.ToString(),
                                Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization}"
                            })
                            .ToListAsync();
                        model.Doctors = doctors;
                    }
                    return View(model);
                }

                // ✅ Create the referral using the CORRECT model (Referral)
                var referral = new Referral
                {
                    PatientId = model.PatientId,
                    FromDoctorId = model.FromDoctorId,
                    ToDoctorId = model.ToDoctorId,
                    Reason = model.Reason,
                    Status = "Pending",
                    CreatedAt = DateTime.Now,
                    Notes = model.Notes,
                    RequiresConsent = requireConsent
                };

                // ✅ Add to the CORRECT DbSet (Referrals, NOT ReferralReports)
                _context.Referrals.Add(referral);
                await _context.SaveChangesAsync();

                // ✅ If consent is required, create a consent record
                if (requireConsent)
                {
                    var consent = new PatientConsent
                    {
                        PatientId = model.PatientId,
                        ReferralId = referral.Id, // ✅ Link to Referral, NOT ReferralReportId
                        ConsentType = "Referral",
                        Status = "Pending",
                        CreatedAt = DateTime.Now
                    };
                    _context.PatientConsents.Add(consent);
                    await _context.SaveChangesAsync();

                    // Link the consent to the referral
                    referral.PatientConsentId = consent.Id;
                    await _context.SaveChangesAsync();
                }

                Console.WriteLine($"✅ Referral saved! ID: {referral.Id}");

                TempData["Success"] = "Patient referred successfully!";
                return RedirectToAction("PatientHistory", new { patientId = model.PatientId });
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌❌❌ EXCEPTION: {ex.Message}");
                Console.WriteLine($"Stack Trace: {ex.StackTrace}");
                TempData["Error"] = $"Error: {ex.Message}";
                return View(model);
            }
        }

    
    // GET: My Referrals (Incoming referrals for the logged-in doctor)
    public async Task<IActionResult> MyReferrals()
    {
        var user = await _userManager.GetUserAsync(User);
        if (user == null)
        {
            return RedirectToAction("Login", "Account");
        }
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }

        var referrals = await _context.Referrals
            .Include(r => r.Patient)
                .ThenInclude(p => p.User)
            .Include(r => r.FromDoctor)
                .ThenInclude(d => d.User)
            .Where(r => r.ToDoctorId == doctor.Id)
            .OrderByDescending(r => r.CreatedAt)
            .ToListAsync();

        return View(referrals);
    }

    // POST: Accept Referral
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AcceptReferral(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }

        var referral = await _context.Referrals
            .FirstOrDefaultAsync(r => r.Id == id && r.ToDoctorId == doctor.Id);

        if (referral == null)
        {
            return NotFound();
        }

        referral.Status = "Accepted";
        referral.ResponseAt = DateTime.Now;

        await _context.SaveChangesAsync();

        TempData["Success"] = "Referral accepted! You now have access to the patient's Level 2 data.";
        return RedirectToAction("MyReferrals");
    }

    // POST: Reject Referral
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> RejectReferral(int id)
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        
        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }

        var referral = await _context.Referrals
            .FirstOrDefaultAsync(r => r.Id == id && r.ToDoctorId == doctor.Id);

        if (referral == null)
        {
            return NotFound();
        }

        referral.Status = "Rejected";
        referral.ResponseAt = DateTime.Now;

        await _context.SaveChangesAsync();

        TempData["Success"] = "Referral rejected.";
        return RedirectToAction("MyReferrals");
    }

    // GET: My Patients (All patients this doctor has seen)
    public async Task<IActionResult> MyPatients()
    {
        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors
            .FirstOrDefaultAsync(d => d.UserId == user.Id);

        if (doctor == null)
        {
            return RedirectToAction("Index", "Home");
        }

        var patients = await _context.Patients
            .Include(p => p.User)
            .Include(p => p.Appointments)
            .Where(p => p.Appointments.Any(a => a.DoctorId == doctor.Id))
            .OrderBy(p => p.User.FirstName)
            .ToListAsync();

        // ✅ Pass doctor ID to the view
        ViewBag.DoctorId = doctor.Id;

        return View(patients);
    }

    // GET: Book Appointment for Referred Patient (Doctor Version)
    public async Task<IActionResult> BookReferredAppointment(int patientId, int doctorId)
    {
        var user = await _userManager.GetUserAsync(User);
        var currentDoctor = await _context.Doctors.FirstOrDefaultAsync(d => d.UserId == user.Id);
        if (currentDoctor == null || currentDoctor.Id != doctorId)
        {
            return Unauthorized();
        }

        var patient = await _context.Patients
            .Include(p => p.User)
            .FirstOrDefaultAsync(p => p.Id == patientId);

        var doctor = await _context.Doctors
            .Include(d => d.User)
            .FirstOrDefaultAsync(d => d.Id == doctorId);

        if (patient == null || doctor == null)
        {
            return NotFound();
        }

        var viewModel = new ReceptionistBookAppointmentViewModel
        {
            PatientId = patientId,
            DoctorId = doctorId,
            PatientName = $"{patient.User.FirstName} {patient.User.LastName}",
            DoctorName = $"Dr. {doctor.User.FirstName} {doctor.User.LastName}",
            AppointmentDate = DateTime.Now.AddDays(1), // Default to tomorrow
            ReasonForVisit = "Referred by another doctor"
        };

        return View("~/Views/Receptionist/BookReferredAppointment.cshtml", viewModel);
    }

    // POST: Book Appointment for Referred Patient (Doctor Version)
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> BookReferredAppointment(ReceptionistBookAppointmentViewModel model)
    {
        if (!ModelState.IsValid)
        {
            var p = await _context.Patients.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == model.PatientId);
            var d = await _context.Doctors.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == model.DoctorId);
            if (p != null) model.PatientName = $"{p.User.FirstName} {p.User.LastName}";
            if (d != null) model.DoctorName = $"Dr. {d.User.FirstName} {d.User.LastName}";
            return View("~/Views/Receptionist/BookReferredAppointment.cshtml", model);
        }

        var user = await _userManager.GetUserAsync(User);
        var doctor = await _context.Doctors.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == model.DoctorId);
        if (doctor == null)
        {
            ModelState.AddModelError("", "Selected doctor not found.");
            var p = await _context.Patients.Include(x => x.User).FirstOrDefaultAsync(x => x.Id == model.PatientId);
            if (p != null) model.PatientName = $"{p.User.FirstName} {p.User.LastName}";
            return View("~/Views/Receptionist/BookReferredAppointment.cshtml", model);
        }

        var startTime = model.AppointmentDate.TimeOfDay;
        var endTime = startTime.Add(TimeSpan.FromMinutes(30));

        var appointment = new Appointment
        {
            PatientId = model.PatientId,
            DoctorId = model.DoctorId,
            AppointmentDate = model.AppointmentDate,
            StartTime = startTime,
            EndTime = endTime,
            Status = "Pending",
            Type = model.Type,
            ReasonForVisit = model.ReasonForVisit ?? "Referred by another doctor",
            Symptoms = string.Empty,
            DoctorNotes = string.Empty,
            ConsultationFee = doctor.ConsultationFee,
            TaxAmount = doctor.ConsultationFee * 0.06m,
            TotalAmount = doctor.ConsultationFee * 1.06m,
            IsPaid = false,
            CreatedAt = DateTime.Now,
            CreatedBy = user?.Id ?? "system",
            UpdatedBy = string.Empty
        };

        _context.Appointments.Add(appointment);
        await _context.SaveChangesAsync();

        TempData["Success"] = $"Appointment booked successfully with Dr. {doctor.User.FirstName} {doctor.User.LastName}!";
        return RedirectToAction("MyReferrals");
    }

    }


}