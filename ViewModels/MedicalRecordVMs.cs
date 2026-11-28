namespace Clinic_Management_System.ViewModels
{
    public class MedicalRecordsIndexVM
    {
        public int Page { get; set; }
        public int TotalPages { get; set; }
        public int TotalCount { get; set; }
        public IReadOnlyList<MedicalRecordListItemVM> Items { get; set; } = Array.Empty<MedicalRecordListItemVM>();
    }

    public class MedicalRecordListItemVM
    {
        public int Id { get; set; }
        public int AppointmentId { get; set; }
        public DateTime? StartsAt { get; set; }               
        public string DoctorName { get; set; } = string.Empty;
        public string SpecializationName { get; set; } = string.Empty;
        public string DiagnosisPreview { get; set; } = string.Empty;
        public int PrescriptionsCount { get; set; }
        public int AttachmentsCount { get; set; }
    }

   
    public class MedicalRecordDetailsVM
    {
        public int Id { get; set; }
        public int AppointmentId { get; set; }
        public DateTime? StartsAt { get; set; }
        public string DoctorName { get; set; } = string.Empty;
        public string SpecializationName { get; set; } = string.Empty;

        public string Diagnosis { get; set; } = string.Empty;
        public string? Symptoms { get; set; }
        public string? Notes { get; set; }

        public List<PrescriptionItemVM> Prescriptions { get; set; } = new();
        public List<AttachmentItemVM> Attachments { get; set; } = new();
    }

    public class PrescriptionItemVM
    {
        public string MedicineName { get; set; } = string.Empty;
        public string Dosage { get; set; } = string.Empty;
        public string Frequency { get; set; } = string.Empty;
        public int DurationDays { get; set; }
    }

    public class AttachmentItemVM
    {
        public int Id { get; set; }
        public string FileName { get; set; } = string.Empty;
    }
}
