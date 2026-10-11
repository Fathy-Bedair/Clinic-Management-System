namespace Clinic_Management_System.ViewModels
{
    public class ContactVM
    {
        [Required(ErrorMessage = "Please enter your name.")]
        [StringLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter a subject.")]
        [StringLength(150)]
        public string Subject { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please write your message.")]
        [StringLength(2000, ErrorMessage = "The message can be up to 2000 characters.")]
        public string Message { get; set; } = string.Empty;
    }
}
