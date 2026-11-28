namespace Clinic_Management_System.Models
{
    public class MedicalRecord
    {
        public int Id { get; set; }
        public int AppointmentId { get; set; }
        public Appointment? Appointment { get; set; }
        public int PatientId { get; set; }
        public Patient Patient { get; set; } = null!;
        public int DoctorId { get; set; }
        public Doctor Doctor { get; set; } = null!;
        public string Diagnosis { get; set; } = string.Empty;
        public string? Symptoms { get; set; }
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<Prescription> Prescriptions { get; set; } = new();
        public List<Attachment> Attachments { get; set; } = new();
    }
}
