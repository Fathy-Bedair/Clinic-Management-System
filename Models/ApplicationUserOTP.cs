namespace Clinic_Management_System.Models
{
    public class ApplicationUserOTP
    {
        public int Id { get; set; }
        public string OTP { get; set; }

        public DateTime CreateAt { get; set; }
        public DateTime ValidTo { get; set; }
        public string ApplicationUserId { get; set; }
        public ApplicationUser ApplicationUser { get; set; }
    }
}
