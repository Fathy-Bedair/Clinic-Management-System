namespace Clinic_Management_System.ViewModels
{

    // ---------- Home ----------
    public class HomeIndexVM
    {
        public List<SpecializationCardVM> Specializations { get; set; } = new();
    }

    public class SpecializationCardVM
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
    }

    // ---------- Contact form ----------
    public class ContactVM
    {
        [Required(ErrorMessage = "Please enter your name.")]
        [StringLength(100, MinimumLength = 2, ErrorMessage = "Please enter your name (2 - 100 characters).")]
        public string Name { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter your email.")]
        [EmailAddress(ErrorMessage = "Please enter a valid email address.")]
        [StringLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please enter a subject.")]
        [StringLength(150, MinimumLength = 3, ErrorMessage = "The subject must be 3 - 150 characters.")]
        public string Subject { get; set; } = string.Empty;

        [Required(ErrorMessage = "Please write your message.")]
        [StringLength(2000, MinimumLength = 10, ErrorMessage = "The message must be 10 - 2000 characters.")]
        public string Message { get; set; } = string.Empty;
        public string? Website { get; set; }
    }
}
