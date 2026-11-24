using Microsoft.AspNetCore.Mvc.Rendering;

namespace Clinic_Management_System.ViewModels
{
    // ---------- Index ----------
    public class AdminAppointmentsIndexVM
    {
        // Filters
        public string? Search { get; set; }
        public string? Status { get; set; }
        public int? DoctorId { get; set; }
        public int? SpecializationId { get; set; }
        public DateOnly? DateFrom { get; set; }
        public DateOnly? DateTo { get; set; }

        // Paging
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }

        // Dropdown data
        public List<string> StatusOptions { get; set; } = new();
        public List<SelectListItem> Doctors { get; set; } = new();
        public List<SelectListItem> Specializations { get; set; } = new();

        public IReadOnlyList<AdminAppointmentListItemVM> Items { get; set; } = new List<AdminAppointmentListItemVM>();
    }

    public class AdminAppointmentListItemVM
    {
        public int Id { get; set; }
        public DateTime StartsAt { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string DoctorName { get; set; } = string.Empty;
        public string SpecializationName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public decimal Fee { get; set; }
        public bool CanCancel { get; set; }
    }

    // ---------- Details----------
    public class AdminAppointmentDetailsVM
    {
        public int Id { get; set; }
        public DateTime StartsAt { get; set; }
        public string Status { get; set; } = string.Empty;
        public decimal Fee { get; set; }
        public bool CanCancel { get; set; }

        public int PatientId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string? PatientPhone { get; set; }

        public int DoctorId { get; set; }
        public string DoctorName { get; set; } = string.Empty;
        public string SpecializationName { get; set; } = string.Empty;
    }
}
