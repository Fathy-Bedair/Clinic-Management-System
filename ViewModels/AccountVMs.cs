using Clinic_Management_System.Validations;
using System.Reflection;

namespace Clinic_Management_System.ViewModels
{

    public class SignInVM
    {
        [Required(ErrorMessage = "Please enter your email or username.")]
        [Display(Name = "Email or Username")]
        public string UserOrEmail { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Display(Name = "Remember me")]
        public bool RememberMe { get; set; }

        public string? ReturnUrl { get; set; }
    }

    // Patients register themselves. Doctors and admins are created by the admin, so there is no role choice here.
    public class SignUpVM
    {
        [Required(ErrorMessage = "Please enter your full name.")]
        [StringLength(150, MinimumLength = 7, ErrorMessage = "Enter your first and last name (at least 7 characters).")]
        [Display(Name = "Full Name")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(256)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your phone number.")]
        [ValidEgyptianPhone]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; } = string.Empty;

        // ASSUMPTION: same types as the Patient entity (DateOnly + the Gender / BloodType enums)
        [Required(ErrorMessage = "Please choose your date of birth.")]
        [DataType(DataType.Date)]
        [Display(Name = "Date of Birth")]
        public DateOnly DateOfBirth { get; set; }

        public PGender Gender { get; set; }

        [BloodType]
        [Display(Name = "Blood Type")]
        public string? BloodType { get; set; }

        // The password rules (length, digits, ...) are enforced by Identity and shown from its errors
        [Required(ErrorMessage = "Please choose a password.")]
        [DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm your password.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The two passwords do not match.")]
        [Display(Name = "Confirm Password")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class ForgotPasswordVM
    {
        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        public string Email { get; set; } = string.Empty;
    }

    public class VerifyOtpVM
    {
        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;       // travels as a hidden field

        [Required(ErrorMessage = "Please enter the 6-digit code.")]
        [RegularExpression(@"^\d{6}$", ErrorMessage = "The code is 6 digits.")]
        [Display(Name = "Verification Code")]
        public string Code { get; set; } = string.Empty;
    }

    // Only reachable right after a correct code: UserId + Token travel as hidden fields (never in a URL)
    public class ResetPasswordVM
    {
        [Required] public string UserId { get; set; } = string.Empty;
        [Required] public string Token { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please choose a new password.")]
        [DataType(DataType.Password)]
        [Display(Name = "New Password")]
        public string Password { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please confirm the new password.")]
        [DataType(DataType.Password)]
        [Compare(nameof(Password), ErrorMessage = "The two passwords do not match.")]
        [Display(Name = "Confirm New Password")]
        public string ConfirmPassword { get; set; } = string.Empty;
    }

    public class ResendConfirmationVM
    {
        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        public string Email { get; set; } = string.Empty;
    }
}
