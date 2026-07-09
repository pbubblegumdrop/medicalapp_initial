using System.ComponentModel.DataAnnotations;

namespace medicalapp.Models.ViewModels;

public class DoctorScheduleFormViewModel
{
    public int? Id { get; set; }

    [Required]
    [Display(Name = "Day of Week")]
    public DayOfWeek DayOfWeek { get; set; } = DayOfWeek.Monday;

    [Required]
    [Display(Name = "Start Time")]
    public TimeOnly StartTime { get; set; } = new(9, 0);

    [Required]
    [Display(Name = "End Time")]
    public TimeOnly EndTime { get; set; } = new(12, 0);

    [Display(Name = "Slot Duration (minutes)")]
    [Range(10, 120, ErrorMessage = "Slot duration must be between 10 and 120 minutes.")]
    public int SlotDuration { get; set; } = 30;

    [Display(Name = "Max Patients Per Day")]
    [Range(1, 100, ErrorMessage = "Max patients must be between 1 and 100.")]
    public int MaxPatientsPerDay { get; set; } = 12;

    [Display(Name = "Available for booking")]
    public bool IsAvailable { get; set; } = true;

    [Display(Name = "Effective From (optional)")]
    [DataType(DataType.Date)]
    public DateTime? StartDate { get; set; }

    [Display(Name = "Effective Until (optional)")]
    [DataType(DataType.Date)]
    public DateTime? EndDate { get; set; }
}
