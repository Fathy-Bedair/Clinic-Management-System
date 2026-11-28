using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Clinic_Management_System.Areas.Patients.Controllers
{
    [Area("Patients")]
    [Authorize(Roles = SD.Patient_Role)]
    public class ProfileController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IRepository<Patient> _patientRepository;
        private readonly IClock _clock;

        public ProfileController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IRepository<Patient> patientRepository,
            IClock clock)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _patientRepository = patientRepository;
            _clock = clock;
        }

        [HttpGet]
        public async Task<IActionResult> Edit(CancellationToken cancellationToken)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user is null)
                return Challenge();

            var patient = await _patientRepository.GetOneAsync(p => p.UserId == user.Id, tracked: false, cancellationToken: cancellationToken);
            if (patient is null)
                return NotFound();

            var editPatientProfileVM = new EditPatientProfileVM
            {
                Email = user.Email ?? string.Empty,
                Name = user.Name,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                DateOfBirth = patient.DateOfBirth,
                Gender = patient.Gender,
                BloodType = patient.BloodType!
            };
            return View(editPatientProfileVM);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(EditPatientProfileVM editPatientProfileVM, CancellationToken cancellationToken)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user is null)
                return Challenge();

            editPatientProfileVM.Email = user.Email ?? string.Empty;

            if (editPatientProfileVM.DateOfBirth > _clock.ClinicToday)
                ModelState.AddModelError(nameof(editPatientProfileVM.DateOfBirth), "Date of birth can't be in the future.");

            if (!ModelState.IsValid)
                return View(editPatientProfileVM);

            var patient = await _patientRepository.GetOneAsync(p => p.UserId == user.Id, tracked: true, cancellationToken: cancellationToken);
            if (patient is null)
                return NotFound();

            user.Name = editPatientProfileVM.Name.Trim();
            user.PhoneNumber = editPatientProfileVM.PhoneNumber.Trim();

            patient.DateOfBirth = editPatientProfileVM.DateOfBirth;
            patient.Gender = editPatientProfileVM.Gender;
            patient.BloodType = editPatientProfileVM.BloodType;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(editPatientProfileVM);
            }

            await _patientRepository.CommitAsync(cancellationToken);
            await _signInManager.RefreshSignInAsync(user);

            TempData["success-notification"] = "Your profile has been updated.";
            return RedirectToAction(nameof(Edit));
        }
        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View(new ChangePasswordVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordVM changePasswordVM)
        {
            if (!ModelState.IsValid)
                return View(changePasswordVM);

            var user = await _userManager.GetUserAsync(User);
            if (user is null)
                return Challenge();

            var result = await _userManager.ChangePasswordAsync(user, changePasswordVM.CurrentPassword, changePasswordVM.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(changePasswordVM);
            }

            await _signInManager.RefreshSignInAsync(user);

            TempData["success-notification"] = "Your password has been changed.";
            return RedirectToAction(nameof(ChangePassword));
        }

    }
}
