using Clinic_Management_System.Validations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Clinic_Management_System.ViewModels
{

    // ---------- Index ----------
    public class AdminDoctorsIndexVM
    {
        public string? Search { get; set; }
        public int? SpecializationId { get; set; }
        public string? Status { get; set; }

        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }

        public List<SelectListItem> Specializations { get; set; } = new();
        public IReadOnlyList<AdminDoctorListItemVM> Items { get; set; } = new List<AdminDoctorListItemVM>();
    }

    public class AdminDoctorListItemVM
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Picture { get; set; }
        public string Specialization { get; set; } = string.Empty;
        public int YearsOfExperience { get; set; }
        public decimal Price { get; set; }
        public bool IsActive { get; set; }
    }

    // ---------- Details ----------
    public class AdminDoctorDetailsVM
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? Picture { get; set; }
        public string Specialization { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int YearsOfExperience { get; set; }
        public string? Bio { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public int TotalAppointments { get; set; }
        public int UpcomingAppointments { get; set; }
        public int PatientsCount { get; set; }
    }

    // ---------- Create / Edit ----------
    public class DoctorFormVM
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Please enter the doctor's name.")]
        [StringLength(150, MinimumLength = 7, ErrorMessage = "Enter the first and last name (at least 7 characters).")]
        [Display(Name = "Full Name")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter the email.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter the phone number.")]
        [ValidEgyptianPhone]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please choose a specialization.")]
        [Display(Name = "Specialization")]
        public int? SpecializationId { get; set; }

        [Range(0, 100000, ErrorMessage = "Please enter a valid consultation fee.")]
        [Display(Name = "Consultation Fee")]
        public decimal Price { get; set; }

        [Range(0, 60, ErrorMessage = "Years of experience must be between 0 and 60.")]
        [Display(Name = "Years of Experience")]
        public int YearsOfExperience { get; set; }

        [StringLength(1000, ErrorMessage = "The bio can be up to 1000 characters.")]
        public string? Bio { get; set; }

        public IFormFile? NewPicture { get; set; }
        public bool RemovePicture { get; set; }
        public string? CurrentPicture { get; set; }
        public List<SelectListItem> Specializations { get; set; } = new();
    }
}
