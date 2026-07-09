using System.ComponentModel.DataAnnotations;

namespace medicalapp.Models.ViewModels
{
    public class RescheduleAppointmentViewModel
    {
        public int AppointmentId { get; set; }

        public string PatientName { get; set; } = string.Empty;

        public string DoctorName { get; set; } = string.Empty;

        public DateTime CurrentDate { get; set; }

        public TimeOnly CurrentStartTime { get; set; }

        public TimeOnly CurrentEndTime { get; set; }

        [Required(ErrorMessage = "Please select a new date")]
        [Display(Name = "New Date")]
        public DateTime NewAppointmentDate { get; set; }

        [Required(ErrorMessage = "Please select a new start time")]
        [Display(Name = "New Start Time")]
        public TimeOnly NewStartTime { get; set; }

        [Required(ErrorMessage = "Please select a new end time")]
        [Display(Name = "New End Time")]
        public TimeOnly NewEndTime { get; set; }
    }
}
