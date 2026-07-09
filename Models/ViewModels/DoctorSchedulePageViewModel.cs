using medicalapp.Models;

namespace medicalapp.Models.ViewModels
{
    public class DoctorSchedulePageViewModel
    {
        public string DoctorName { get; set; } = string.Empty;
        public List<Schedule> Schedules { get; set; } = new();
    }
}
