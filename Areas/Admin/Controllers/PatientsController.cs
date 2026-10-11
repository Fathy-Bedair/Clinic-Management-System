using Mapster;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Clinic_Management_System.Areas.Admin.Controllers
{
    [Area("Admin")]
    public class PatientsController : Controller
    {
        private readonly IRepository<Patient> _patientRepository;
        private readonly UserManager<ApplicationUser> _userManager;

        public PatientsController(IRepository<Patient> patientRepository, UserManager<ApplicationUser> userManager)
        {
            _patientRepository = patientRepository;
            _userManager = userManager;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var patients = await _patientRepository.GetAsync(tracked: false,include: p=>p.Include(u => u.User), cancellationToken: cancellationToken);
            return View(patients);
        }

        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var patient = await _patientRepository.GetOneAsync(e => e.Id == id, tracked: false, include: p => p.Include(a => a.Appointments).ThenInclude(d => d.Doctor).Include(m => m.MedicalRecords).Include(u => u.User), cancellationToken: cancellationToken);
            if (patient == null)
            {
                return NotFound();
            }
            return View(patient);
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var patient = await _patientRepository.GetOneAsync(e => e.Id == id,include: p => p.Include(u => u.User), tracked: false, cancellationToken: cancellationToken);
            var editPatientVM = new EditPatientVM
            {
                Id = patient.Id,
                Name = patient.User.Name,
                Email = patient.User.Email,
                PhoneNumber = patient.User.PhoneNumber,
                DateOfBirth = patient.DateOfBirth,
                Gender = patient.Gender,
                BloodType = patient.BloodType,
                IsActive = patient.User.IsActive
            };

            if (editPatientVM == null)
            {
                return NotFound();
            }
            return View(editPatientVM);
        }

        [HttpPost]
        public async Task<IActionResult> Edit(EditPatientVM editPatientVM, CancellationToken cancellationToken)
        {

            if (!ModelState.IsValid)
            {
                return View(editPatientVM);
            }

            var patient = await _patientRepository.GetOneAsync(e => e.Id == editPatientVM.Id, include: p => p.Include(u => u.User), cancellationToken: cancellationToken);

            if(patient == null || patient.User == null)
            {
                return NotFound();
            }

            patient.DateOfBirth = editPatientVM.DateOfBirth;
            patient.Gender = editPatientVM.Gender;
            patient.BloodType = editPatientVM.BloodType ?? string.Empty;

            var user = patient.User;
            user.Name = editPatientVM.Name;
            user.PhoneNumber = editPatientVM.PhoneNumber;
            user.IsActive = editPatientVM.IsActive;
            user.Email = editPatientVM.Email;

            var result = await _userManager.UpdateAsync(user);
            if(!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                return View(editPatientVM);
            }

            _patientRepository.Update(patient);
            await _patientRepository.CommitAsync(cancellationToken);
            return RedirectToAction(nameof(Index));
        }
    }
}
