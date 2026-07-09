using System.ComponentModel.DataAnnotations;

namespace medicalapp.Models.ViewModels
{
    // public class RescheduleAppointmentViewModel
    // {
    //     public int AppointmentId { get; set; }

    //     [Display(Name = "Patient")]
    //     public string PatientName { get; set; }

    //     [Display(Name = "Doctor")]
    //     public string DoctorName { get; set; }

    //     [Display(Name = "Current Date")]
    //     public DateTime CurrentDate { get; set; }

    //     [Display(Name = "Current Start Time")]
    //     public TimeSpan CurrentStartTime { get; set; }

    //     [Display(Name = "Current End Time")]
    //     public TimeSpan CurrentEndTime { get; set; }

    //     [Required(ErrorMessage = "Please select a new date")]
    //     [Display(Name = "New Date")]
    //     public DateTime NewAppointmentDate { get; set; }

    //     [Required(ErrorMessage = "Please select a new start time")]
    //     [Display(Name = "New Start Time")]
    //     public TimeSpan NewStartTime { get; set; }

    //     [Required(ErrorMessage = "Please select a new end time")]
    //     [Display(Name = "New End Time")]
    //     public TimeSpan NewEndTime { get; set; }
    // }


    public class RescheduleAppointmentViewModel
{
    public int AppointmentId { get; set; }

    // ✅ Display-only — NO [Required]
    public string PatientName { get; set; }

    // ✅ Display-only — NO [Required]
    public string DoctorName { get; set; }

    // ✅ Display-only — NO [Required]
    public DateTime CurrentDate { get; set; }

    // ✅ Display-only — NO [Required]
    public TimeSpan CurrentStartTime { get; set; }

    // ✅ Display-only — NO [Required]
    public TimeSpan CurrentEndTime { get; set; }

    // ✅ User input — KEEP [Required]
    [Required(ErrorMessage = "Please select a new date")]
    public DateTime NewAppointmentDate { get; set; }

    // ✅ User input — KEEP [Required]
    [Required(ErrorMessage = "Please select a new start time")]
    public TimeSpan NewStartTime { get; set; }

    // ✅ User input — KEEP [Required]
    [Required(ErrorMessage = "Please select a new end time")]
    public TimeSpan NewEndTime { get; set; }



    
}
}




//"In the rescheduling form, only the fields
//  that the patient actively interacts with (New Date, New 
// Start Time, New End Time) are marked as required. The other 
// fields (Patient Name, Doctor Name, Current Date, Current Time)
//  are display-only fields that are automatically populated from the database. They are not user inputs, so they do not require validation."