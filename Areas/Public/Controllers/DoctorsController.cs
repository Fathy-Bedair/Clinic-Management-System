using Microsoft.AspNetCore.Mvc;

namespace Clinic_Management_System.Areas.Public.Controllers
{
    [Area("Public")]
    public class DoctorsController : Controller
    {
        private readonly IRepository<Doctor> _doctorRepository;
        private readonly IRepository<Specialization> _specializationRepository;

        public DoctorsController(IRepository<Doctor> doctorRepository, IRepository<Specialization> specializationRepository)
        {
            _doctorRepository = doctorRepository;
            _specializationRepository = specializationRepository;
        }
        public async Task<IActionResult> Index(string? name, int? specializationId, CancellationToken cancellationToken)
        {
            var doctors = await _doctorRepository.GetAsync(tracked: false,include:d=>d.Include(d => d.User).Include(d => d.Specialization) ,orderBy: d => d.OrderBy(d => d.User.Name), cancellationToken: cancellationToken);

            if (specializationId is not null)
                doctors = doctors.Where(d => d.SpecializationId == specializationId);

            if (!string.IsNullOrWhiteSpace(name))
            {
                var term = name.Trim().ToLower();
                doctors = doctors.Where(d => d.User.Name.ToLower().Contains(term));
            }

            var specializations = await _specializationRepository.GetAsync(tracked: false, cancellationToken: cancellationToken);

            var doctorsIndexVM = new DoctorsIndexVM
            {
                Name = name,
                SpecializationId = specializationId,
                Doctors = doctors.ToList(),
                Specializations = specializations.ToList(),

            };
            return View(doctorsIndexVM);
        }

        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var doctor = await _doctorRepository.GetOneAsync(d => d.Id == id, include: d => d.Include(d => d.User).Include(d => d.Specialization), tracked: false, cancellationToken: cancellationToken);
            if (doctor is null)
                return NotFound();

            return View(doctor);


        }
    }
}
