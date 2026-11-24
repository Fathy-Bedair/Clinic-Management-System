using Clinic_Management_System.Validations;

namespace Clinic_Management_System.ViewModels
{
    public class EditDoctorProfileVM
    {
        // ----- shown read-only-----
        [Display(Name = "Email")]
        public string Email { get; set; } = string.Empty;

        [Display(Name = "Specialization")]
        public string Specialization { get; set; } = string.Empty;

        public string? CurrentPicture { get; set; }

        // ----- editable -----
        [Required(ErrorMessage = "Please enter your name.")]
        [StringLength(100)]
        [Display(Name = "Full Name")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your phone number.")]
        [ValidEgyptianPhone]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; } = string.Empty;

        [StringLength(1000, ErrorMessage = "The bio can be up to 1000 characters.")]
        [Display(Name = "Bio")]
        public string? Bio { get; set; }

        [Range(0, 100000, ErrorMessage = "Please enter a valid consultation fee.")]
        [Display(Name = "Consultation Fee")]
        public decimal Price { get; set; }

        [Range(0, 60, ErrorMessage = "Years of experience must be between 0 and 60.")]
        [Display(Name = "Years of Experience")]
        public int YearsOfExperience { get; set; }

        // ----- picture -----
        public IFormFile? NewPicture { get; set; }
        public bool RemovePicture { get; set; }
    }
}
