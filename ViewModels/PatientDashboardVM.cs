namespace Clinic_Management_System.ViewModels
{
    public class PatientDashboardVM
    {
        public int UpcomingCount { get; set; }
        public int CompletedVisitsCount { get; set; }
        public int PrescriptionsCount { get; set; }

        public List<DashboardAppointmentVM> UpcomingAppointments { get; set; } = new();

        public DashboardAppointmentVM? LastVisit { get; set; }
    }

    public class DashboardAppointmentVM
    {
        public int Id { get; set; }
        public DateTime StartsAt { get; set; }
        public string DoctorName { get; set; } = string.Empty;
        public string SpecializationName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }
}