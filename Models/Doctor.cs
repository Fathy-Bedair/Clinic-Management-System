namespace Clinic_Management_System.Models
{
    public class Doctor
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public int SpecializationId { get; set; }
        public string? Bio { get; set; }
        public decimal ConsultationFee { get; set; }
        public int YearsOfExperience { get; set; }
        public ApplicationUser User { get; set; } = null!;
        public Specialization Specialization { get; set; } = null!;
        public List<DoctorSchedule> Schedules { get; set; }= new();
        public List<Appointment> Appointments { get; set; }= new();
        public List<MedicalRecord> MedicalRecords { get; set; }= new();
    }
}
