namespace Clinic_Management_System.ViewModels
{
    public class DoctorsIndexVM
    {
        public string Name { get; set; } = string.Empty;
        public int? SpecializationId { get; set; }
        public string? ProfilePicture { get; set; }

        public List<Doctor> Doctors { get; set; }
        public List<Specialization> Specializations { get; set; }
    }
}
