using Microsoft.AspNetCore.Mvc.Rendering;
using System.ComponentModel.DataAnnotations;

namespace medicalapp.Models.ViewModels
{
    public class ReceptionistBookAppointmentViewModel
    {
        // [Required]
        // public int PatientId { get; set; }
        // public string PatientName { get; set; } // NEW

        // [Required]
        // public int DoctorId { get; set; }
        // public string DoctorName { get; set; } // NEW

        // [Required]
        // public DateTime AppointmentDate { get; set; }

        // [Required]
        // public string ReasonForVisit { get; set; }

        // public string Symptoms { get; set; }
        
        // [Required]
        // public string Type { get; set; } = "In-Person";

        // // For dropdowns (if needed elsewhere)
        // public List<SelectListItem> Patients { get; set; } = new();
        // public List<SelectListItem> Doctors { get; set; } = new();

        [Required(ErrorMessage = "Please select a patient")]
        public int PatientId { get; set; }
        public List<SelectListItem> Patients { get; set; } = new();

        [Required(ErrorMessage = "Please select a doctor")]
        public int DoctorId { get; set; }
        public List<SelectListItem> Doctors { get; set; } = new();

        [Required(ErrorMessage = "Please select a date and time")]
        public DateTime AppointmentDate { get; set; }

        [Required(ErrorMessage = "Please provide a reason for the visit")]
        public string ReasonForVisit { get; set; }

        public string? Symptoms { get; set; }

        public string? Type { get; set; } = "In-Person";

        // ✅ THESE ARE DISPLAY-ONLY - Remove [Required]
        public string? PatientName { get; set; }
        public string? DoctorName { get; set; }    


    }
}