using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using medicalapp.Data;
using medicalapp.Models;
using medicalapp.Models.ViewModels;

namespace medicalapp.Controllers
{
    [Authorize(Roles = "Patient")]
    public class PatientController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;

        public PatientController(ApplicationDbContext context, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _userManager = userManager;
        }

        // GET: Patient Dashboard
        public async Task<IActionResult> Dashboard()
        {
            var user = await _userManager.GetUserAsync(User);
            var patient = await _context.Patients
                .Include(p => p.Appointments)
                    .ThenInclude(a => a.Doctor)
                    .ThenInclude(d => d.User)
                .Include(p => p.Prescriptions)
                .FirstOrDefaultAsync(p => p.UserId == user.Id);

            if (patient == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var viewModel = new PatientDashboardViewModel
            {
                PatientId = patient.Id,
                FullName = $"{user.FirstName} {user.LastName}",
                UpcomingAppointments = patient.Appointments
                    .Where(a => a.AppointmentDate >= DateTime.Today && a.Status != "Cancelled")
                    .OrderBy(a => a.AppointmentDate)
                    .Take(3)
                    .ToList(),
                PastAppointments = patient.Appointments
                    .Where(a => a.AppointmentDate < DateTime.Today || a.Status == "Completed")
                    .OrderByDescending(a => a.AppointmentDate)
                    .Take(3)
                    .ToList(),
                UpcomingCount = patient.Appointments
                    .Count(a => a.AppointmentDate >= DateTime.Today && a.Status != "Cancelled"),
                PastCount = patient.Appointments
                    .Count(a => a.AppointmentDate < DateTime.Today || a.Status == "Completed"),
                ActivePrescriptions = await _context.Prescriptions
                    .Where(p => p.PatientId == patient.Id && p.Status == "Active")
                    .ToListAsync()
            };

            return View(viewModel);
        }

        // GET: Book Appointment
        public async Task<IActionResult> BookAppointment()
        {
            var viewModel = new BookAppointmentViewModel
            {
                Doctors = await _context.Doctors
                    .Include(d => d.User)
                    .Where(d => d.IsVerified)
                    .Select(d => new SelectListItem
                    {
                        Value = d.Id.ToString(),
                        Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization}"
                    })
                    .ToListAsync()
            };
            return View(viewModel);
        }

        // POST: Book Appointment
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> BookAppointment(BookAppointmentViewModel model)
        {
            try
            {
                Console.WriteLine("=== BOOKING APPOINTMENT ===");
                Console.WriteLine($"DoctorId: {model.DoctorId}");
                Console.WriteLine($"AppointmentDate: {model.AppointmentDate}");
                Console.WriteLine($"ReasonForVisit: {model.ReasonForVisit}");

                if (!ModelState.IsValid)
                {
                    Console.WriteLine("ModelState is invalid!");
                    foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
                    {
                        Console.WriteLine($"Error: {error.ErrorMessage}");
                    }

                    model.Doctors = await _context.Doctors
                        .Include(d => d.User)
                        .Where(d => d.IsVerified)
                        .Select(d => new SelectListItem
                        {
                            Value = d.Id.ToString(),
                            Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization}"
                        })
                        .ToListAsync();
                    return View(model);
                }

                var user = await _userManager.GetUserAsync(User);
                if (user == null)
                {
                    TempData["Error"] = "User not found. Please login again.";
                    return RedirectToAction("Login", "Account");
                }
                Console.WriteLine($"User: {user.Email}");

                var patient = await _context.Patients.FirstOrDefaultAsync(p => p.UserId == user.Id);
                if (patient == null)
                {
                    TempData["Error"] = "Patient profile not found. Please contact support.";
                    return RedirectToAction("Dashboard");
                }
                Console.WriteLine($"PatientId: {patient.Id}");

                var doctor = await _context.Doctors.FindAsync(model.DoctorId);
                if (doctor == null)
                {
                    ModelState.AddModelError("", "Selected doctor not found.");
                    model.Doctors = await _context.Doctors
                        .Include(d => d.User)
                        .Where(d => d.IsVerified)
                        .Select(d => new SelectListItem
                        {
                            Value = d.Id.ToString(),
                            Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization}"
                        })
                        .ToListAsync();
                    return View(model);
                }
                Console.WriteLine($"DoctorId: {doctor.Id}, Fee: {doctor.ConsultationFee}");

                var startTime = model.AppointmentDate.TimeOfDay;
                var endTime = startTime.Add(TimeSpan.FromMinutes(30));

                var appointment = new Appointment
                {
                    PatientId = patient.Id,
                    DoctorId = model.DoctorId,
                    AppointmentDate = model.AppointmentDate,
                    StartTime = startTime,
                    EndTime = endTime,
                    Status = "Pending",
                    Type = model.Type,
                    ReasonForVisit = model.ReasonForVisit ?? string.Empty,
                    Symptoms = model.Symptoms ?? string.Empty,
                    DoctorNotes = string.Empty,
                    ConsultationFee = doctor.ConsultationFee,
                    TaxAmount = doctor.ConsultationFee * 0.06m,
                    TotalAmount = doctor.ConsultationFee * 1.06m,
                    IsPaid = false,
                    PaymentMethod = string.Empty,
                    PaymentReference = string.Empty,
                    CreatedAt = DateTime.Now,
                    CreatedBy = user.Id,
                    UpdatedBy = string.Empty
                };

                Console.WriteLine("Adding appointment to context...");
                _context.Appointments.Add(appointment);
                await _context.SaveChangesAsync();
                Console.WriteLine("Appointment saved successfully!");

                TempData["Success"] = "Appointment booked successfully! Please wait for doctor confirmation.";
                return RedirectToAction("Dashboard");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"ERROR: {ex.Message}");
                Console.WriteLine($"STACK: {ex.StackTrace}");
                TempData["Error"] = $"Failed to book appointment: {ex.Message}";
                return RedirectToAction("Dashboard");
            }
        }

        // GET: My Appointments
        public async Task<IActionResult> Appointments()
        {
            var user = await _userManager.GetUserAsync(User);
            var patient = await _context.Patients
                .Include(p => p.Appointments)
                    .ThenInclude(a => a.Doctor)
                    .ThenInclude(d => d.User)
                .FirstOrDefaultAsync(p => p.UserId == user.Id);

            if (patient == null)
            {
                return RedirectToAction("Index", "Home");
            }

            return View(patient.Appointments ?? new List<Appointment>());
        }

        // GET: Request Medical Report
        public async Task<IActionResult> RequestMedicalReport()
        {
            var user = await _userManager.GetUserAsync(User);
            var patient = await _context.Patients
                .Include(p => p.Appointments)
                    .ThenInclude(a => a.Doctor)
                    .ThenInclude(d => d.User)
                .FirstOrDefaultAsync(p => p.UserId == user.Id);

            if (patient == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var doctorList = patient.Appointments
                .Where(a => a.Status == "Completed" || a.Status == "Confirmed")
                .Select(a => a.Doctor)
                .Distinct()
                .ToList();

            if (!doctorList.Any())
            {
                TempData["Error"] = "You don't have any completed or confirmed appointments yet.";
                return RedirectToAction("Dashboard");
            }

            var viewModel = new MedicalReportRequestViewModel
            {
                Doctors = doctorList.Select(d => new SelectListItem
                {
                    Value = d.Id.ToString(),
                    Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization} ({d.Department})"
                }).ToList()
            };

            return View(viewModel);
        }

        // POST: Request Medical Report
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RequestMedicalReport(MedicalReportRequestViewModel model)
        {
            if (!ModelState.IsValid)
            {
                var user = await _userManager.GetUserAsync(User);
                var patient = await _context.Patients
                    .Include(p => p.Appointments)
                        .ThenInclude(a => a.Doctor)
                        .ThenInclude(d => d.User)
                    .FirstOrDefaultAsync(p => p.UserId == user.Id);

                if (patient != null)
                {
                    var doctorList = patient.Appointments
                        .Where(a => a.Status == "Completed" || a.Status == "Confirmed")
                        .Select(a => a.Doctor)
                        .Distinct()
                        .ToList();

                    model.Doctors = doctorList.Select(d => new SelectListItem
                    {
                        Value = d.Id.ToString(),
                        Text = $"Dr. {d.User.FirstName} {d.User.LastName} - {d.Specialization} ({d.Department})"
                    }).ToList();
                }
                return View(model);
            }

            var currentUser = await _userManager.GetUserAsync(User);
            var currentPatient = await _context.Patients
                .FirstOrDefaultAsync(p => p.UserId == currentUser.Id);

            if (currentPatient == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var request = new MedicalReportRequest
            {
                PatientId = currentPatient.Id,
                DoctorId = model.DoctorId,
                Reason = model.Reason,
                DateFrom = model.DateFrom,
                DateTo = model.DateTo,
                Status = "Pending",
                RequestDate = DateTime.Now
            };

            _context.MedicalReportRequests.Add(request);
            await _context.SaveChangesAsync();

            TempData["Success"] = "Your medical report request has been submitted to your selected doctor.";
            return RedirectToAction("Dashboard");
        }




        // // POST: Update Patient Profile
        // [HttpPost]
        // [ValidateAntiForgeryToken]
        // public async Task<IActionResult> UpdateProfile(PatientProfileViewModel model)
        // {

        //     Console.WriteLine("=== UPDATE PROFILE ===");
        //     Console.WriteLine($"Phone: {model.PhoneNumber}");
        //     Console.WriteLine($"Email: {model.Email}");
        //     Console.WriteLine($"Address: {model.Address}");


        //     if (!ModelState.IsValid)
        //     {
        //         return View("Profile", model);
        //     }

        //     var user = await _userManager.GetUserAsync(User);
        //     var patient = await _context.Patients
        //         .Include(p => p.User)
        //         .FirstOrDefaultAsync(p => p.UserId == user.Id);

        //     if (patient == null)
        //     {
        //         return NotFound();
        //     }

        //     // // ✅ Update ONLY editable fields
        //     // patient.User.PhoneNumber = model.PhoneNumber;
        //     // patient.User.Email = model.Email;
        //     // patient.User.Address = model.Address;
        //     // patient.EmergencyContactName = model.EmergencyContactName;
        //     // patient.EmergencyContactPhone = model.EmergencyContactPhone;
        //     // patient.EmergencyContactRelationship = model.EmergencyContactRelationship;

        //     await _context.SaveChangesAsync();

        //     TempData["Success"] = "Profile updated successfully!";
        //     return RedirectToAction("Profile");
        // }



        // GET: Reschedule Appointment (Patient)
        public async Task<IActionResult> RescheduleAppointment(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            var patient = await _context.Patients
                .FirstOrDefaultAsync(p => p.UserId == user.Id);

            if (patient == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var appointment = await _context.Appointments
                .Include(a => a.Doctor)
                    .ThenInclude(d => d.User)
                .FirstOrDefaultAsync(a => a.Id == id && a.PatientId == patient.Id);

            if (appointment == null)
            {
                return NotFound();
            }

            // ✅ Only allow reschedule if status is Pending or Confirmed
            if (appointment.Status != "Pending" && appointment.Status != "Confirmed")
            {
                TempData["Error"] = "This appointment cannot be rescheduled.";
                return RedirectToAction("Appointments");
            }

            var viewModel = new RescheduleAppointmentViewModel
            {
                AppointmentId = appointment.Id,
                PatientName = $"{user.FirstName} {user.LastName}",
                DoctorName = $"Dr. {appointment.Doctor.User.FirstName} {appointment.Doctor.User.LastName}",
                CurrentDate = appointment.AppointmentDate,
                CurrentStartTime = appointment.StartTime,
                CurrentEndTime = appointment.EndTime,
                NewAppointmentDate = appointment.AppointmentDate,
                NewStartTime = appointment.StartTime,
                NewEndTime = appointment.EndTime
            };

            return View(viewModel);
        }

        // // POST: Reschedule Appointment (Patient)
        // [HttpPost]
        // [ValidateAntiForgeryToken]
        // public async Task<IActionResult> RescheduleAppointment(RescheduleAppointmentViewModel model)
        // {

        //     Console.WriteLine("🔥🔥🔥 POST METHOD HIT 🔥🔥🔥");
        //     Console.WriteLine($"AppointmentId: {model.AppointmentId}");
        //     Console.WriteLine($"New Date: {model.NewAppointmentDate}");
        //     Console.WriteLine($"New Start: {model.NewStartTime}");
        //     Console.WriteLine($"New End: {model.NewEndTime}");
        //     Console.WriteLine($"ModelState IsValid: {ModelState.IsValid}");
            
        //     if (!ModelState.IsValid)
        //     {
        //         Console.WriteLine("❌ ModelState INVALID!");
        //         foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
        //         {
        //             Console.WriteLine($"Error: {error.ErrorMessage}");
        //         }
                
        //         // Reload the view data
        //         var currentUser  = await _userManager.GetUserAsync(User);
        //         var currentAppointment  = await _context.Appointments
        //             .Include(a => a.Doctor)
        //                 .ThenInclude(d => d.User)
        //             .FirstOrDefaultAsync(a => a.Id == model.AppointmentId);
                
        //         model.PatientName = $"{currentUser.FirstName} {currentUser.LastName}";
        //         model.DoctorName = $"Dr. {currentAppointment?.Doctor?.User?.FirstName} {currentAppointment?.Doctor?.User?.LastName}";
        //         model.CurrentDate = currentAppointment?.AppointmentDate ?? DateTime.Now;
        //         model.CurrentStartTime = currentAppointment?.StartTime ?? TimeSpan.Zero;
        //         model.CurrentEndTime = currentAppointment?.EndTime ?? TimeSpan.Zero;
                
        //         return View(model);
        //     }

        //     var user = await _userManager.GetUserAsync(User);
        //     var patient = await _context.Patients
        //         .FirstOrDefaultAsync(p => p.UserId == user.Id);

        //     if (patient == null)
        //     {
        //         return RedirectToAction("Index", "Home");
        //     }

        //     var appointment = await _context.Appointments
        //         .FirstOrDefaultAsync(a => a.Id == model.AppointmentId && a.PatientId == patient.Id);

        //     if (appointment == null)
        //     {
        //         return NotFound();
        //     }

        //     // ✅ Only allow reschedule if status is Pending or Confirmed
        //     if (appointment.Status != "Pending" && appointment.Status != "Confirmed")
        //     {
        //         TempData["Error"] = "This appointment cannot be rescheduled.";
        //         return RedirectToAction("Appointments");
        //     }

        //     // ✅ Check if the new slot is available
        //     var conflictingAppointment = await _context.Appointments
        //         .AnyAsync(a => a.DoctorId == appointment.DoctorId
        //                     && a.Id != appointment.Id
        //                     && a.AppointmentDate.Date == model.NewAppointmentDate.Date
        //                     && a.Status != "Cancelled"
        //                     && ((model.NewStartTime >= a.StartTime && model.NewStartTime < a.EndTime)
        //                         || (model.NewEndTime > a.StartTime && model.NewEndTime <= a.EndTime)
        //                         || (model.NewStartTime <= a.StartTime && model.NewEndTime >= a.EndTime)));

        //     if (conflictingAppointment)
        //     {
        //         ModelState.AddModelError("", "The selected time slot is already booked. Please choose a different time.");
        //         return View(model);
        //     }

        //     // ✅ Update the appointment
        //     appointment.AppointmentDate = model.NewAppointmentDate;
        //     appointment.StartTime = model.NewStartTime;
        //     appointment.EndTime = model.NewEndTime;
        //     appointment.UpdatedAt = DateTime.Now;
        //     appointment.UpdatedBy = user.Id;
        //     appointment.Status = "Pending"; // Reset to pending for doctor re-approval

        //     await _context.SaveChangesAsync();

        //     TempData["Success"] = "Appointment rescheduled successfully! Please wait for doctor confirmation.";
        //     return RedirectToAction("Appointments");
        // }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> RescheduleAppointment(RescheduleAppointmentViewModel model)
        {
            Console.WriteLine("🔥🔥🔥 POST METHOD HIT 🔥🔥🔥");
            Console.WriteLine($"AppointmentId: {model.AppointmentId}");
            Console.WriteLine($"New Date: {model.NewAppointmentDate}");
            Console.WriteLine($"New Start: {model.NewStartTime}");
            Console.WriteLine($"New End: {model.NewEndTime}");
            Console.WriteLine($"ModelState IsValid: {ModelState.IsValid}");

            if (!ModelState.IsValid)
            {
                Console.WriteLine("❌ ModelState INVALID!");
                foreach (var error in ModelState.Values.SelectMany(v => v.Errors))
                {
                    Console.WriteLine($"Error: {error.ErrorMessage}");
                }
                
                // ✅ Use different variable names
                var currentUser = await _userManager.GetUserAsync(User);
                var currentAppointment = await _context.Appointments
                    .Include(a => a.Doctor)
                        .ThenInclude(d => d.User)
                    .FirstOrDefaultAsync(a => a.Id == model.AppointmentId);
                
                model.PatientName = $"{currentUser.FirstName} {currentUser.LastName}";
                model.DoctorName = $"Dr. {currentAppointment?.Doctor?.User?.FirstName} {currentAppointment?.Doctor?.User?.LastName}";
                model.CurrentDate = currentAppointment?.AppointmentDate ?? DateTime.Now;
                model.CurrentStartTime = currentAppointment?.StartTime ?? TimeSpan.Zero;
                model.CurrentEndTime = currentAppointment?.EndTime ?? TimeSpan.Zero;
                
                return View(model);
            }

            var user = await _userManager.GetUserAsync(User);
            var patient = await _context.Patients
                .FirstOrDefaultAsync(p => p.UserId == user.Id);

            if (patient == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a => a.Id == model.AppointmentId && a.PatientId == patient.Id);

            if (appointment == null)
            {
                return NotFound();
            }

            // ✅ Only allow reschedule if status is Pending or Confirmed
            if (appointment.Status != "Pending" && appointment.Status != "Confirmed")
            {
                TempData["Error"] = "This appointment cannot be rescheduled.";
                return RedirectToAction("Appointments");
            }

            // ✅ Check if the new slot is available
            var conflictingAppointment = await _context.Appointments
                .AnyAsync(a => a.DoctorId == appointment.DoctorId
                            && a.Id != appointment.Id
                            && a.AppointmentDate.Date == model.NewAppointmentDate.Date
                            && a.Status != "Cancelled"
                            && ((model.NewStartTime >= a.StartTime && model.NewStartTime < a.EndTime)
                                || (model.NewEndTime > a.StartTime && model.NewEndTime <= a.EndTime)
                                || (model.NewStartTime <= a.StartTime && model.NewEndTime >= a.EndTime)));

            if (conflictingAppointment)
            {
                ModelState.AddModelError("", "The selected time slot is already booked. Please choose a different time.");
                return View(model);
            }

            // ✅ Update the appointment
            appointment.AppointmentDate = model.NewAppointmentDate;
            appointment.StartTime = model.NewStartTime;
            appointment.EndTime = model.NewEndTime;
            appointment.UpdatedAt = DateTime.Now;
            appointment.UpdatedBy = user.Id;
            appointment.Status = "Pending";

            await _context.SaveChangesAsync();

            TempData["Success"] = "Appointment rescheduled successfully! Please wait for doctor confirmation.";
            return RedirectToAction("Appointments");
        }

        // POST: Cancel Appointment (Patient)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> CancelAppointment(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            var patient = await _context.Patients
                .FirstOrDefaultAsync(p => p.UserId == user.Id);

            if (patient == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var appointment = await _context.Appointments
                .FirstOrDefaultAsync(a => a.Id == id && a.PatientId == patient.Id);

            if (appointment == null)
            {
                return NotFound();
            }

            // ✅ Only allow cancellation if status is Pending or Confirmed
            if (appointment.Status != "Pending" && appointment.Status != "Confirmed")
            {
                TempData["Error"] = "This appointment cannot be cancelled.";
                return RedirectToAction("Appointments");
            }

            appointment.Status = "Cancelled";
            appointment.UpdatedAt = DateTime.Now;
            appointment.UpdatedBy = user.Id;

            await _context.SaveChangesAsync();

            TempData["Success"] = "Appointment cancelled successfully!";
            return RedirectToAction("Appointments");
        }


        // GET: Patient Profile
        public async Task<IActionResult> Profile()
        {
            var user = await _userManager.GetUserAsync(User);
            var patient = await _context.Patients
                .Include(p => p.User)
                .Include(p => p.Appointments)
                    .ThenInclude(a => a.Doctor)
                    .ThenInclude(d => d.User)
                .FirstOrDefaultAsync(p => p.UserId == user.Id);

            if (patient == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var viewModel = new PatientProfileViewModel
            {
                Patient = patient,
                User = patient.User,
                Appointments = patient.Appointments
                    .Where(a => a.Status == "Completed" || a.Status == "Confirmed")
                    .OrderByDescending(a => a.AppointmentDate)
                    .ToList(),
                // // ✅ Populate editable fields
                // PhoneNumber = patient.User.PhoneNumber,
                // Email = patient.User.Email,
                // Address = patient.User.Address,
                // EmergencyContactName = patient.EmergencyContactName,
                // EmergencyContactPhone = patient.EmergencyContactPhone,
                // EmergencyContactRelationship = patient.EmergencyContactRelationship
            };

            return View(viewModel);
        }

        // GET: Appointment Details (Patient View)
        public async Task<IActionResult> AppointmentDetails(int id)
        {
            var user = await _userManager.GetUserAsync(User);
            var patient = await _context.Patients
                .FirstOrDefaultAsync(p => p.UserId == user.Id);

            if (patient == null)
            {
                return RedirectToAction("Index", "Home");
            }

            var appointment = await _context.Appointments
                .Include(a => a.Patient)
                    .ThenInclude(p => p.User)
                .Include(a => a.Doctor)
                    .ThenInclude(d => d.User)
                .Include(a => a.Prescriptions)
                .FirstOrDefaultAsync(a => a.Id == id && a.PatientId == patient.Id);

            if (appointment == null)
            {
                return NotFound();
            }

            return View(appointment);
        }


    }
}