namespace Clinic_Management_System.ViewModels
{
    public class AdminDashboardVM
    {
        public int ActiveDoctors { get; set; }
        public int ActivePatients { get; set; }
        public int TodayAppointments { get; set; }
        public int PendingAppointments { get; set; }
        public decimal RevenueThisMonth { get; set; }
    }
}
