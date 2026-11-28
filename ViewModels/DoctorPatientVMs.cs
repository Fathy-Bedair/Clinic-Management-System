namespace Clinic_Management_System.ViewModels
{
    // ---------- My Patients(list) ----------
    public class DoctorPatientsIndexVM
    {
        public string? Search { get; set; }
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }
        public IReadOnlyList<DoctorPatientListItemVM> Items { get; set; } = new List<DoctorPatientListItemVM>();
    }

    public class DoctorPatientListItemVM
    {
        public int PatientId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public int Age { get; set; }
        public string Gender { get; set; } = string.Empty;
        public int AppointmentsCount { get; set; }
        public DateTime? LastVisit { get; set; }
        public DateTime? NextAppointment { get; set; }
    }

    // ---------- One patient's history WITH this doctor ----------
    public class DoctorPatientDetailsVM
    {
        public int PatientId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public int Age { get; set; }
        public string Gender { get; set; } = string.Empty;
        public string? BloodType { get; set; } = string.Empty;

        public List<PatientAppointmentRowVM> Appointments { get; set; } = new();
        public List<PatientRecordRowVM> Records { get; set; } = new();
    }

    public class PatientAppointmentRowVM
    {
        public int Id { get; set; }
        public DateTime StartsAt { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? ReasonForVisit { get; set; }
    }

    public class PatientRecordRowVM
    {
        public int Id { get; set; }
        public DateTime? StartsAt { get; set; }
        public string DiagnosisPreview { get; set; } = string.Empty;
        public int PrescriptionsCount { get; set; }
        public int AttachmentsCount { get; set; }
    }
}