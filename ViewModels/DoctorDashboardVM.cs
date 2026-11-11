namespace Clinic_Management_System.ViewModels
{
    public class DoctorDashboardVM
    {
        public int TodayCount { get; set; }
        public int WeekCount { get; set; }
        public string WeekLabel { get; set; } = string.Empty;
        public int TotalPatients { get; set; }

        public bool HasWorkingHours { get; set; } = true;

        public DoctorAppointmentVM? NextAppointment { get; set; }

        public IReadOnlyList<DoctorAppointmentVM> TodayAppointments { get; set; } = new List<DoctorAppointmentVM>();
    }
}
