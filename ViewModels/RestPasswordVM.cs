namespace Clinic_Management_System.ViewModels
{
    public class RestPasswordVM
    {
        public string UserId { get; set; }
        [Required, DataType(DataType.Password)]
        public string Password { get; set; } = string.Empty;
        [Required, DataType(DataType.Password), Compare(nameof(Password))]
        public string ConfirmPassword { get; set; }= string.Empty;
    }
}
