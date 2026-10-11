using Microsoft.AspNetCore.Identity;

namespace Clinic_Management_System.Models
{
    public class ApplicationUser : IdentityUser
    {
        [MinLength(7, ErrorMessage = "You Must Enter your First Name and Last Name")]
        [MaxLength(150)]
        public string Name { get; set; } = string.Empty;
        public string? ProfilePicture { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.Now;
        public bool IsActive { get; set; } = true;
        public List<ApplicationUserOTP> OTPs { get; set; }
    }
}
