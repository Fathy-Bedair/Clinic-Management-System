using Microsoft.AspNetCore.Identity;

namespace Clinic_Management_System.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string Name { get; set; } = string.Empty;
        public string? ProfilePicture { get; set; }
        public DateTime CreatedAt { get; set; } = DateTime.UtcNow;
        public bool IsActive { get; set; } = true;
        public List<ApplicationUserOTP> OTPs { get; set; } = new();
    }
}
