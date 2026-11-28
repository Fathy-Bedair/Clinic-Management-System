namespace Clinic_Management_System.ViewModels
{
    public class DoctorAppointmentsIndexVM
    {
        public string Filter { get; set; } = "today";          // today | upcoming | past (split by date)
        public string? StatusFilter { get; set; }              // a Status name, or null = all
        public string? Search { get; set; }                    // patient name

        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;

        // Tab counters (they respect the status + search filters)
        public int TodayCount { get; set; }
        public int UpcomingCount { get; set; }
        public int PastCount { get; set; }

        public List<string> StatusOptions { get; set; } = new();
        public IReadOnlyList<DoctorAppointmentVM> Items { get; set; } = new List<DoctorAppointmentVM>();
    }

    public class DoctorAppointmentVM
    {
        public int Id { get; set; }
        public DateTime StartsAt { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string? ReasonForVisit { get; set; }
        public string Status { get; set; } = string.Empty;     // enum name as text

        // Only the transitions that are allowed RIGHT NOW (computed by DoctorAppointmentRules)
        public bool CanConfirm { get; set; }
        public bool CanWriteRecord { get; set; }
    }

    // ---------- Details ----------
    public class DoctorAppointmentDetailsVM
    {
        public int Id { get; set; }
        public DateTime StartsAt { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? ReasonForVisit { get; set; }

        // Basic patient data
        public string PatientName { get; set; } = string.Empty;
        public string? PatientPhone { get; set; }
        public int? PatientAge { get; set; }
        public string PatientGender { get; set; } = string.Empty;
        public string? PatientBloodType { get; set; } = string.Empty;

        // Allowed transitions
        public bool CanConfirm { get; set; }
        public bool CanCancel { get; set; }
        public bool CanMarkNoShow { get; set; }
        public bool CanWriteRecord { get; set; }

        public int? MedicalRecordId { get; set; }
    }
}