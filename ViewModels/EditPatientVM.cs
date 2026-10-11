using Clinic_Management_System.Validations;

namespace Clinic_Management_System.ViewModels
{
    public class EditPatientVM
    {
        public int Id { get; set; }
        [Required]
        [MinLength(7, ErrorMessage = "ou Must Enter your First Name and Last Name")]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [ValidEgyptianPhone]
        public string PhoneNumber { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        [Required]
        public DateTime DateOfBirth { get; set; }

        [Required]
        public PGender Gender { get; set; }

        public string? BloodType { get; set; }
    }
}
