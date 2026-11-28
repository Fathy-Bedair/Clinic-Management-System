namespace Clinic_Management_System.Models
{
    public enum PGender
    {
        Male,
        Female
    }
    public class Patient
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public DateOnly DateOfBirth { get; set; }
        public PGender Gender { get; set; }
        public string? BloodType { get; set; }
        public ApplicationUser User { get; set; } = null!;
        public List<Appointment> Appointments { get; set; } = new();
        public List<MedicalRecord> MedicalRecords { get; set; } = new();

    }
}
