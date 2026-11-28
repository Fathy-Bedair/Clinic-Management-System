using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace Clinic_Management_System.Areas.Doctors.Controllers
{
    [Area("Doctors")]
    [Authorize(Roles = SD.Doctor_Role)]
    public class ProfileController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly IRepository<Doctor> _doctorRepository;
        private readonly IProfileImageStorage _imageStorage;

        public ProfileController(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            IRepository<Doctor> doctorRepository,
            IProfileImageStorage imageStorage)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _doctorRepository = doctorRepository;
            _imageStorage = imageStorage;
        }

        // ------------------------------------------------------------------ Edit
        [HttpGet]
        public async Task<IActionResult> Edit(CancellationToken cancellationToken)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user is null)
                return Challenge();

            var doctor = await GetDoctorAsync(user.Id, tracked: false, cancellationToken);
            if (doctor is null)
                return NotFound();

            var model = new EditDoctorProfileVM
            {
                Name = user.Name,
                PhoneNumber = user.PhoneNumber ?? string.Empty,
                Bio = doctor.Bio,
                Price = doctor.ConsultationFee,
                YearsOfExperience = doctor.YearsOfExperience
            };
            FillDisplay(model, user, doctor);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(5_000_000)]
        public async Task<IActionResult> Edit(EditDoctorProfileVM model, CancellationToken cancellationToken)
        {
            var user = await _userManager.GetUserAsync(User);
            if (user is null)
                return Challenge();

            var doctor = await GetDoctorAsync(user.Id, tracked: true, cancellationToken);
            if (doctor is null)
                return NotFound();

            FillDisplay(model, user, doctor);

            var picture = model.NewPicture is { Length: > 0 } ? model.NewPicture : null;
            if (picture is not null)
            {
                var error = await _imageStorage.ValidateAsync(picture, cancellationToken);
                if (error is not null)
                    ModelState.AddModelError(nameof(model.NewPicture), error);
            }

            if (!ModelState.IsValid)
                return View(model);

            var oldPicture = user.ProfilePicture;
            string? newPicture = null;
            var userSaved = false;

            try
            {
                if (picture is not null)
                    newPicture = await _imageStorage.SaveAsync(picture, cancellationToken);

                user.Name = model.Name.Trim();
                user.PhoneNumber = model.PhoneNumber.Trim();

                if (newPicture is not null)
                    user.ProfilePicture = newPicture;
                else if (model.RemovePicture)
                    user.ProfilePicture = null;

                doctor.Bio = string.IsNullOrWhiteSpace(model.Bio) ? null : model.Bio.Trim();
                doctor.ConsultationFee = model.Price;
                doctor.YearsOfExperience = model.YearsOfExperience;

                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded)
                {
                    _imageStorage.Delete(newPicture);
                    foreach (var error in result.Errors)
                        ModelState.AddModelError(string.Empty, error.Description);
                    return View(model);
                }
                userSaved = true;

                await _doctorRepository.CommitAsync(cancellationToken);
                await _signInManager.RefreshSignInAsync(user);
            }
            catch
            {
                if (!userSaved)
                    _imageStorage.Delete(newPicture);
                throw;
            }

            if (!string.Equals(oldPicture, user.ProfilePicture, StringComparison.Ordinal))
                _imageStorage.Delete(oldPicture);

            TempData["success-notification"] = "Your profile has been updated.";
            return RedirectToAction(nameof(Edit));
        }

        // ------------------------------------------------------------------ Change password
        [HttpGet]
        public IActionResult ChangePassword()
        {
            return View(new ChangePasswordVM());     
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ChangePassword(ChangePasswordVM model)
        {
            if (!ModelState.IsValid)
                return View(model);

            var user = await _userManager.GetUserAsync(User);
            if (user is null)
                return Challenge();

            var result = await _userManager.ChangePasswordAsync(user, model.CurrentPassword, model.NewPassword);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }

            await _signInManager.RefreshSignInAsync(user);

            TempData["success-notification"] = "Your password has been changed.";
            return RedirectToAction(nameof(ChangePassword));
        }

        // ------------------------------------------------------------------ helpers
        private Task<Doctor?> GetDoctorAsync(string userId, bool tracked, CancellationToken cancellationToken) =>
            _doctorRepository.GetOneAsync(
                d => d.UserId == userId,
                include: query => query.Include(d => d.Specialization),
                tracked: tracked,
                cancellationToken: cancellationToken);

        private static void FillDisplay(EditDoctorProfileVM model, ApplicationUser user, Doctor doctor)
        {
            model.Email = user.Email ?? string.Empty;
            model.Specialization = doctor.Specialization.Name;
            model.CurrentPicture = user.ProfilePicture;
        }
    }
}
