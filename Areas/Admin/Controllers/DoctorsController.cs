using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Clinic_Management_System.Areas.Admin.Controllers
{
    [Area("Admin")] 
    public class DoctorsController : Controller
    {
        private readonly IRepository<Doctor> _doctorRepository;
        private readonly IRepository<Specialization> _specializationRepository;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IEmailSender _emailSender;

        public DoctorsController(IRepository<Doctor> doctorRepository, IRepository<Specialization> specializationRepository, UserManager<ApplicationUser> userManager, IEmailSender emailSender)
        {
            _doctorRepository = doctorRepository;
            _specializationRepository = specializationRepository;
            _userManager = userManager;
            _emailSender = emailSender;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            
            var doctors = await _doctorRepository.GetAsync(tracked: false, include:d => d.Include(s => s.Specialization).Include(u => u.User), cancellationToken: cancellationToken);
            return View(doctors);
        }

        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var doctor = await _doctorRepository.GetOneAsync(e=>e.Id == id, tracked: false, include:d => d.Include(s => s.Specialization).Include(u => u.User), cancellationToken: cancellationToken);
            if (doctor == null)
            {
                return NotFound();
            }
            return View(doctor);
        }

        [HttpGet]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            var specializations = await _specializationRepository.GetAsync(tracked: false, cancellationToken: cancellationToken);
            var viewModel = new CreateDoctorVM
            {
                Specializations = specializations
            };
            return View(viewModel);
        }

        [HttpPost]
        public async Task<IActionResult> Create(CreateDoctorVM doctorvm, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                var specializations = await _specializationRepository.GetAsync(cancellationToken: cancellationToken);
                doctorvm.Specializations = specializations;
                return View(doctorvm);
            }

            // Normalize the phone number to start with "0" if it starts with "+20" or "0020"
            if (doctorvm.PhoneNumber.StartsWith("+20"))
            {
                doctorvm.PhoneNumber = "0" + doctorvm.PhoneNumber.Substring(3);
            }

            else if (doctorvm.PhoneNumber.StartsWith("0020"))
            {
                doctorvm.PhoneNumber = "0" + doctorvm.PhoneNumber.Substring(4);
            }

            var user = new ApplicationUser
            {
                UserName = doctorvm.Email,
                Email = doctorvm.Email,
                Name = doctorvm.Name,
                PhoneNumber = doctorvm.PhoneNumber,
                IsActive = true,
                EmailConfirmed = true
            };
            string randomPassword = "Dr@" + Guid.NewGuid().ToString("N").Substring(0, 6) + "Aa1";

            var result = await _userManager.CreateAsync(user, randomPassword);

            if(!result.Succeeded)
            {
                foreach (var error in result.Errors)
                {
                    ModelState.AddModelError(string.Empty, error.Description);
                }
                var specializations = await _specializationRepository.GetAsync(cancellationToken: cancellationToken);
                doctorvm.Specializations = specializations;
                return View(doctorvm);
            }

            await _userManager.AddToRoleAsync(user, SD.Doctor_Role);

            var doctor = new Doctor
            {
                UserId = user.Id,
                SpecializationId = doctorvm.SpecializationId,
                YearsOfExperience = doctorvm.YearsOfExperience,
                ConsultationFee = doctorvm.ConsultationFee,
            };

            await _doctorRepository.AddAsync(doctor);
            await _doctorRepository.CommitAsync(cancellationToken);

            string emailBody = $@"
            <div style='direction: rtl; text-align: right; font-family: Arial;'>
                <h2>Welcome Dr. {doctorvm.Name}</h2>
                <p>Your account has been created successfully on the clinic management system.</p>
                <p><strong>Email for login:</strong> {doctorvm.Email}</p>
                <p><strong>Temporary password:</strong> <span style='background-color: #eee; padding: 5px; font-weight: bold;'>{randomPassword}</span></p>
                <p>Please log in and change your password as soon as possible.</p>
            </div>";

            await _emailSender.SendEmailAsync(doctorvm.Email, "Login Information for Your New Account", emailBody);

            TempData["Success"] = "Doctor added successfully and password sent to their email.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var doctor = await _doctorRepository.GetOneAsync(e => e.Id == id,include: d => d.Include(u => u.User), tracked: false, cancellationToken: cancellationToken);
            if (doctor == null || doctor.User == null)
            {
                return NotFound();
            }
            var specializations = await _specializationRepository.GetAsync(tracked: false, cancellationToken: cancellationToken);


            var doctorVM = new EditDoctorVM
            {
                Id = doctor.Id,
                Name = doctor.User.Name,
                Email = doctor.User.Email,
                PhoneNumber = doctor.User.PhoneNumber,
                SpecializationId = doctor.SpecializationId,
                YearsOfExperience = doctor.YearsOfExperience,
                ConsultationFee = doctor.ConsultationFee,
                IsActive = doctor.User.IsActive,
                Specializations = specializations
            };

            return View(doctorVM);
        }
        [HttpPost]
        public async Task<IActionResult> Edit(EditDoctorVM doctorVM, CancellationToken cancellationToken)
        {
            if (!ModelState.IsValid)
            {
                return View(doctorVM);
            }

            //Normalize the phone number to start with "0" if it starts with "+20" or "0020"
            if (doctorVM.PhoneNumber.StartsWith("+20"))
            {
                doctorVM.PhoneNumber = "0" + doctorVM.PhoneNumber.Substring(3);
            }
            else if (doctorVM.PhoneNumber.StartsWith("0020"))
            {
                doctorVM.PhoneNumber = "0" + doctorVM.PhoneNumber.Substring(4);
            }

            var doctor = await _doctorRepository.GetOneAsync(d => d.Id == doctorVM.Id, include:e=>e.Include(d => d.User));
            if (doctor == null || doctor.User == null)
            {
                return NotFound();
            }
            doctor.SpecializationId = doctorVM.SpecializationId;
            doctor.YearsOfExperience = doctorVM.YearsOfExperience;
            doctor.ConsultationFee = doctorVM.ConsultationFee;

            var user = doctor.User;
            user.Name = doctorVM.Name;
            user.PhoneNumber = doctorVM.PhoneNumber;
            user.IsActive = doctorVM.IsActive;
            user.Email = doctorVM.Email;

            await _userManager.UpdateAsync(user);
            _doctorRepository.Update(doctor);
            await _doctorRepository.CommitAsync(cancellationToken);
            TempData["Success"] = "Doctor updated successfully.";
            return RedirectToAction(nameof(Index));
        }

    }
}
