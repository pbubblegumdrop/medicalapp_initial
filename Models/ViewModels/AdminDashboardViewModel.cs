using medicalapp.Models;

namespace medicalapp.Models.ViewModels
{
    public class AdminDashboardViewModel
    {
        public int TotalUsers { get; set; }
        public int TotalPatients { get; set; }
        public int TotalDoctors { get; set; }
        public int TotalAppointments { get; set; }
        public int TodayAppointments { get; set; }
        public int PendingAppointments { get; set; }

        public List<ApplicationUser> RecentUsers { get; set; } = new();
        public List<Appointment> RecentAppointments { get; set; } = new();

        public List<DashboardChartCountItem> AppointmentStatusChart { get; set; } = new();
        public List<DashboardChartAmountItem> MonthlyRevenueChart { get; set; } = new();
    }

    public class DashboardChartCountItem
    {
        public string Label { get; set; } = string.Empty;
        public int Count { get; set; }
        public string Color { get; set; } = "#6c757d";
    }

    public class DashboardChartAmountItem
    {
        public string Label { get; set; } = string.Empty;
        public decimal Amount { get; set; }
    }
}