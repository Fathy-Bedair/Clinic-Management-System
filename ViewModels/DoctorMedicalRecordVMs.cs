namespace Clinic_Management_System.ViewModels
{
    public class MedicalRecordFormVM
    {
        public int Id { get; set; }
        public int AppointmentId { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public DateTime? StartsAt { get; set; }
        public List<AttachmentItemVM> ExistingAttachments { get; set; } = new();

        [Required(ErrorMessage = "Please write the diagnosis.")]
        [StringLength(1000, ErrorMessage = "The diagnosis can be up to 1000 characters.")]
        public string Diagnosis { get; set; } = string.Empty;

        [StringLength(2000, ErrorMessage = "The symptoms can be up to 2000 characters.")]
        public string? Symptoms { get; set; }

        [StringLength(2000, ErrorMessage = "The notes can be up to 2000 characters.")]
        public string? Notes { get; set; }
        [MaxLength(20, ErrorMessage = "A prescription can have up to 20 medicines.")]
        public List<PrescriptionFormVM> Prescriptions { get; set; } = new();
        public List<IFormFile> NewFiles { get; set; } = new();
        public List<int> RemoveAttachmentIds { get; set; } = new();
    }

    public class PrescriptionFormVM
    {
        [Required(ErrorMessage = "Medicine name is required.")]
        [StringLength(150)]
        public string MedicineName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Dosage is required.")]
        [StringLength(100)]
        public string Dosage { get; set; } = string.Empty;

        [Required(ErrorMessage = "Frequency is required.")]
        [StringLength(100)]
        public string Frequency { get; set; } = string.Empty;

        [Range(1, 365, ErrorMessage = "Duration must be between 1 and 365 days.")]
        public int DurationDays { get; set; } = 7;
    }

    // ---------- Details (the doctor's read-only view) ----------
    public class DoctorMedicalRecordDetailsVM
    {
        public int Id { get; set; }
        public int AppointmentId { get; set; }
        public DateTime? StartsAt { get; set; }
        public string PatientName { get; set; } = string.Empty;
        public string Diagnosis { get; set; } = string.Empty;
        public string? Symptoms { get; set; }
        public string? Notes { get; set; }
        public DateTime CreatedAt { get; set; }
        public bool CanEdit { get; set; }

        public List<PrescriptionItemVM> Prescriptions { get; set; } = new();
        public List<AttachmentItemVM> Attachments { get; set; } = new();
    }
}
