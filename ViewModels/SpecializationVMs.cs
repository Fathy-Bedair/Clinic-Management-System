namespace Clinic_Management_System.ViewModels
{

    // ---------- Index ----------
    public class AdminSpecializationsIndexVM
    {
        public string? Search { get; set; }
        public int Page { get; set; } = 1;
        public int TotalPages { get; set; } = 1;
        public int TotalCount { get; set; }
        public IReadOnlyList<SpecializationListItemVM> Items { get; set; } = new List<SpecializationListItemVM>();
    }

    public class SpecializationListItemVM
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public int DoctorsCount { get; set; }   // doctors linked to it (inactive ones included): decides if it can be deleted
    }

    // ---------- Create / Edit ----------
    public class SpecializationVM
    {
        public int Id { get; set; }   // 0 = new

        [Required(ErrorMessage = "Please enter the specialization name.")]
        [StringLength(100, ErrorMessage = "The name can be up to 100 characters.")]
        public string Name { get; set; } = string.Empty;

        [StringLength(500, ErrorMessage = "The description can be up to 500 characters.")]
        public string? Description { get; set; }
    }
}
