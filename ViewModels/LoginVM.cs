namespace Clinic_Management_System.ViewModels
{
    public class LoginVM
    {
        [Required]
        public string UserOREmail { get; set; } = string.Empty;
        [Required, DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
        public bool RememberMe { get; set; } = false;
        public string? ReturnUrl { get; set; } = null;
    }
}
