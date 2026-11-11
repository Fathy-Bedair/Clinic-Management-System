using Microsoft.AspNetCore.Mvc.Rendering;

namespace Clinic_Management_System.ViewModels
{
    public class BookAppointmentVM
    {
        [Required]
        [Display(Name = "Specialization")]
        public int? SpecializationId { get; set; }

        [Required]
        [Display(Name = "Doctor")]
        public int? DoctorId { get; set; }

        [Required]
        [DataType(DataType.Date)]
        public DateOnly? Date { get; set; }

        [Required]
        public TimeOnly? Time { get; set; }

        [StringLength(500)]
        [Display(Name = "Reason for visit")]
        public string? ReasonForVisit { get; set; }

        public List<SelectListItem> Specializations { get; set; } = new();
    }

    public class AppointmentsIndexVM
    {
        public string Filter { get; set; } = "upcoming";
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;

        public int UpcomingCount { get; set; }
        public int PastCount { get; set; }
        public int CancelledCount { get; set; }

        public IReadOnlyList<AppointmentListItemVM> Items { get; set; } = new List<AppointmentListItemVM>();
    }

    public class AppointmentListItemVM
    {
        public int Id { get; set; }
        public DateTime StartsAt { get; set; }
        public string DoctorName { get; set; } = string.Empty;
        public string SpecializationName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;   
        public bool CanCancel { get; set; }
    }

    public class AppointmentDetailsVM
    {
        public int Id { get; set; }
        public DateTime StartsAt { get; set; }
        public string DoctorName { get; set; } = string.Empty;
        public string SpecializationName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string? ReasonForVisit { get; set; }
        public bool CanCancel { get; set; }
        public int? MedicalRecordId { get; set; }
    }
}
