using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Clinic_Management_System.Areas.Public.Controllers
{
    [Area("Public")]
    public class DoctorsController : Controller
    {
        private const int PageSize = 12;

        private readonly IRepository<Doctor> _doctorRepository;
        private readonly IRepository<Specialization> _specializationRepository;

        public DoctorsController(
            IRepository<Doctor> doctorRepository,
            IRepository<Specialization> specializationRepository)
        {
            _doctorRepository = doctorRepository;
            _specializationRepository = specializationRepository;
        }

        // ------------------------------------------------------------------ Index
        public async Task<IActionResult> Index(string? name, int? specializationId, int page = 1, CancellationToken cancellationToken = default)
        {
            var term = name?.Trim() ?? string.Empty;

            var doctors = (await _doctorRepository.GetAsync(
                            d => d.User.IsActive
                                 && (specializationId == null || d.SpecializationId == specializationId)
                                 && (term == "" || d.User.Name.Contains(term)),
                            include: query => query.Include(d => d.User).Include(d => d.Specialization),
                            orderBy: query => query.OrderBy(d => d.User.Name),
                            tracked: false,
                            cancellationToken: cancellationToken)).ToList();

            var totalPages = Math.Max(1, (int)Math.Ceiling(doctors.Count / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);


            var specializations = await _specializationRepository.GetAsync(
                            orderBy: query => query.OrderBy(s => s.Name),
                            tracked: false,
                            cancellationToken: cancellationToken);

            var model = new DoctorsListVM
            {
                Name = term == "" ? null : term,
                SpecializationId = specializationId,
                Page = page,
                TotalPages = totalPages,
                TotalCount = doctors.Count,
                Specializations = specializations.Select(s => new SelectListItem(s.Name, s.Id.ToString())).ToList(),
                Doctors = doctors.Skip((page - 1) * PageSize).Take(PageSize)
                    .Select(d => new DoctorCardVM
                    {
                        Id = d.Id,
                        Name = d.User.Name,
                        Picture = d.User.ProfilePicture,
                        Specialization = d.Specialization.Name,
                        YearsOfExperience = d.YearsOfExperience
                    })
                    .ToList()
            };

            return View(model);
        }

        // ------------------------------------------------------------------ Details
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var doctor = await _doctorRepository.GetOneAsync(
                           d => d.Id == id && d.User.IsActive,
                           include: query => query.Include(d => d.User).Include(d => d.Specialization),
                           tracked: false,
                           cancellationToken: cancellationToken);
            
            if (doctor is null)
                return NotFound();

            var model = new DoctorPublicDetailsVM
            {
                Id = doctor.Id,
                Name = doctor.User.Name,
                Picture = doctor.User.ProfilePicture,
                Specialization = doctor.Specialization.Name,
                Bio = doctor.Bio,
                Price = doctor.ConsultationFee,
                YearsOfExperience = doctor.YearsOfExperience
            };

            return View(model);


        }
    }
}
