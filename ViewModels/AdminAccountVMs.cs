using Clinic_Management_System.Validations;

namespace Clinic_Management_System.ViewModels
{

    // ---------- Index (Super Admin only) ----------
    public class AdminAccountsIndexVM
    {
        public string? Search { get; set; }
        public IReadOnlyList<AdminAccountListItemVM> Items { get; set; } = new List<AdminAccountListItemVM>();
    }

    public class AdminAccountListItemVM
    {
        public string Id { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool IsActive { get; set; }
        public bool IsMe { get; set; }
    }

    // ---------- Create ----------
    public class AdminAccountCreateVM
    {
        [Required(ErrorMessage = "Please enter the admin's name.")]
        [StringLength(150, MinimumLength = 7, ErrorMessage = "Enter the first and last name (at least 7 characters).")]
        [Display(Name = "Full Name")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter the email.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(256)]
        [Display(Name = "Email (login name)")]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter the phone number.")]
        [ValidEgyptianPhone]
        [Display(Name = "Phone Number")]
        public string PhoneNumber { get; set; } = string.Empty;

        // The Identity password rules are enforced by UserManager and shown from its errors
        [Required(ErrorMessage = "Please set a temporary password.")]
        [DataType(DataType.Password)]
        [Display(Name = "Temporary Password")]
        public string TempPassword { get; set; } = string.Empty;
    }
}
