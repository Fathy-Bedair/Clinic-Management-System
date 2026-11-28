namespace Clinic_Management_System.ViewModels
{

    // ---------- Index ----------
    public class AdminPatientsIndexVM
    {
        public string? Search { get; set; }
        public string? Status { get; set; }

        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }

        public IReadOnlyList<AdminPatientListItemVM> Items { get; set; } = new List<AdminPatientListItemVM>();
    }

    public class AdminPatientListItemVM
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public int Age { get; set; }
        public string Gender { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public bool IsActive { get; set; }
    }

    // ---------- Details ----------
    public class AdminPatientDetailsVM
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public bool EmailConfirmed { get; set; }
        public string? Phone { get; set; }
        public DateOnly DateOfBirth { get; set; }
        public int Age { get; set; }
        public string Gender { get; set; } = string.Empty;
        public string? BloodType { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public bool IsActive { get; set; }

        public int TotalAppointments { get; set; }
        public int CompletedAppointments { get; set; }
        public int CancelledAppointments { get; set; }
        public int UpcomingAppointments { get; set; }
        public List<AdminPatientAppointmentRowVM> Appointments { get; set; } = new();
    }

    public class AdminPatientAppointmentRowVM
    {
        public int Id { get; set; }
        public DateTime StartsAt { get; set; }
        public string DoctorName { get; set; } = string.Empty;
        public string SpecializationName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }
}
