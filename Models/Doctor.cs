using Clinic_Management_System.Validations;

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

        [ValidateNever]
        public ApplicationUser User { get; set; } = null!;
        [ValidateNever]
        public Specialization Specialization { get; set; } = null!;
        [ValidateNever]
        public List<DoctorSchedule> Schedules { get; set; }
        [ValidateNever]
        public List<Appointment> Appointments { get; set; }
        [ValidateNever]
        public List<MedicalRecord> MedicalRecords { get; set; }
    }
}
