using Clinic_Management_System.Validations;

namespace Clinic_Management_System.ViewModels
{
    public class RegisterPatientVM
    {
        [Required]
        public string Name { get; set; } = string.Empty;
        [Required, DataType(DataType.EmailAddress)]
        public string Email { get; set; } = string.Empty;
        [Required,ValidEgyptianPhone]
        public string PhoneNumber { get; set; } = string.Empty;
        [Required, DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
        [Required, DataType(DataType.Password), Compare("Password", ErrorMessage = "Password and Confirm Password do not match.")]
        public string ConfirmPassword { get; set; } = string.Empty;
        [Required]
        public DateTime DateOfBirth { get; set; }
        [Required]
        public PGender Gender { get; set; }
        [Required]
        public string BloodType { get; set; } = string.Empty;
    }
}
