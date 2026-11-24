using Microsoft.AspNetCore.Mvc.Rendering;

namespace Clinic_Management_System.ViewModels
{
    // ---------- Public doctors list ----------
    public class DoctorsListVM
    {
        public string? Name { get; set; }
        public int? SpecializationId { get; set; }

        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }

        public List<SelectListItem> Specializations { get; set; } = new();
        public IReadOnlyList<DoctorCardVM> Doctors { get; set; } = new List<DoctorCardVM>();
    }

    public class DoctorCardVM
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Picture { get; set; }
        public string Specialization { get; set; } = string.Empty;
        public int YearsOfExperience { get; set; }
    }

    // ---------- Public doctor profile----------
    public class DoctorPublicDetailsVM
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Picture { get; set; }
        public string Specialization { get; set; } = string.Empty;
        public string? Bio { get; set; }
        public decimal Price { get; set; }
        public int YearsOfExperience { get; set; }
    }
}
