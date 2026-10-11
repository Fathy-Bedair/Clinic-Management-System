using Clinic_Management_System.Validations;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Clinic_Management_System.ViewModels
{
    public class EditDoctorVM
    {
        public int Id { get; set; }
        [Required]
        public string Name { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        [ValidEgyptianPhone]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        public int SpecializationId { get; set; }

        [Required]
        public int YearsOfExperience { get; set; }

        [Required]
        public decimal ConsultationFee { get; set; }

        public bool IsActive { get; set; }

        public IEnumerable<Specialization>? Specializations { get; set; }
    }
}
