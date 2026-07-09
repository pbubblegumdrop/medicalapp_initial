using medicalapp.Models;

namespace medicalapp.Models.ViewModels
{
    public class ReceptionistDashboardViewModel
    {
        public int TodayCount { get; set; }
        public int PendingCount { get; set; }
        public int ActiveTodayCount { get; set; }
        public List<Appointment> TodayAppointments { get; set; } = new();
    }
}
