using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System.Security.Cryptography;

namespace Clinic_Management_System.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles =$"{SD.Super_Admin_Role},{SD.Admin_Role}")]
    public class DoctorsController : Controller
    {
        private const int PageSize = 10;

        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IRepository<Doctor> _doctorRepository;
        private readonly IRepository<Specialization> _specializationRepository;
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IProfileImageStorage _imageStorage;
        private readonly IEmailSender _emailSender;
        private readonly ApplicationDbContext _context;
        private readonly IClock _clock;

        public DoctorsController(
            UserManager<ApplicationUser> userManager,
            IRepository<Doctor> doctorRepository,
            IRepository<Specialization> specializationRepository,
            IRepository<Appointment> appointmentRepository,
            IProfileImageStorage imageStorage,
            IEmailSender emailSender,
            ApplicationDbContext context,
            IClock clock)
        {
            _userManager = userManager;
            _doctorRepository = doctorRepository;
            _specializationRepository = specializationRepository;
            _appointmentRepository = appointmentRepository;
            _imageStorage = imageStorage;
            _emailSender = emailSender;
            _context = context;
            _clock = clock;
        }

        // ------------------------------------------------------------------ Index
        public async Task<IActionResult> Index(string? search, int? specializationId, string? status, int page = 1, CancellationToken cancellationToken = default)
        {
            var term = search?.Trim() ?? string.Empty;

            status = status?.ToLowerInvariant() switch
            {
                "active" => "active",
                "inactive" => "inactive",
                _ => null
            };
            bool? active = status is null ? null : status == "active";

            var (doctors, totalCount) = await _doctorRepository.GetPagedAsync(
        pageNumber: page,
        pageSize: PageSize,
        expression: d => (specializationId == null || d.SpecializationId == specializationId)
                         && (active == null || d.User.IsActive == active)
                         && (term == "" || d.User.Name.Contains(term) || d.User.Email!.Contains(term)),
        include: query => query.Include(d => d.User).Include(d => d.Specialization),
        orderBy: query => query.OrderBy(d => d.User.Name),
        tracked: false,
        cancellationToken: cancellationToken);

            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var model = new AdminDoctorsIndexVM
            {
                Search = term == "" ? null : term,
                SpecializationId = specializationId,
                Status = status,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                Items = doctors.Select(d => new AdminDoctorListItemVM
                {
                    Id = d.Id,
                    Name = d.User.Name,
                    Email = d.User.Email ?? string.Empty,
                    Picture = d.User.ProfilePicture,
                    Specialization = d.Specialization.Name,
                    YearsOfExperience = d.YearsOfExperience,
                    Price = d.ConsultationFee,
                    IsActive = d.User.IsActive
                }).ToList()
            };

            await FillSpecializationsAsync(model.Specializations, cancellationToken);
            return View(model);
        }

        // ------------------------------------------------------------------ Details
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var doctor = await GetDoctorAsync(id, tracked: false, cancellationToken);
            if (doctor is null)
                return NotFound();

            var appointments = (await _appointmentRepository.GetAsync(
                a => a.DoctorId == id && a.Status != Status.Cancelled,
                tracked: false,
                cancellationToken: cancellationToken)).ToList();

            var now = _clock.ClinicNow;

            var model = new AdminDoctorDetailsVM
            {
                Id = doctor.Id,
                Name = doctor.User.Name,
                Email = doctor.User.Email ?? string.Empty,
                Phone = doctor.User.PhoneNumber,
                Picture = doctor.User.ProfilePicture,
                Specialization = doctor.Specialization.Name,
                Price = doctor.ConsultationFee,
                YearsOfExperience = doctor.YearsOfExperience,
                Bio = doctor.Bio,
                IsActive = doctor.User.IsActive,
                CreatedAt = doctor.User.CreatedAt,

                TotalAppointments = appointments.Count,
                UpcomingAppointments = appointments.Count(a =>
                    (a.Status == Status.Pending || a.Status == Status.Confirmed) && AppointmentRules.StartsAt(a) >= now),
                PatientsCount = appointments.Select(a => a.PatientId).Distinct().Count()
            };

            return View(model);
        }

        // ------------------------------------------------------------------ Create
        [HttpGet]
        public async Task<IActionResult> Create(CancellationToken cancellationToken)
        {
            var model = new DoctorFormVM();
            await FillSpecializationsAsync(model.Specializations, cancellationToken);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(5_000_000)]
        public async Task<IActionResult> Create(DoctorFormVM model, CancellationToken cancellationToken)
        {
            var picture = model.NewPicture is { Length: > 0 } ? model.NewPicture : null;
            await ValidatePictureAsync(model, picture, cancellationToken);
            await ValidateSpecializationAsync(model, cancellationToken);

            if (!ModelState.IsValid)
                return await ReturnFormAsync(model, cancellationToken);

            model.PhoneNumber = NormalizeEgyptianPhoneNumber(model.PhoneNumber);
            string? picturePath = null;

            try
            {
                if (picture is not null)
                    picturePath = await _imageStorage.SaveAsync(picture, cancellationToken);

                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);


                var user = new ApplicationUser
                {
                    UserName = model.Email.Trim(),
                    Email = model.Email.Trim(),
                    Name = model.Name.Trim(),
                    PhoneNumber = model.PhoneNumber.Trim(),
                    ProfilePicture = picturePath,
                    EmailConfirmed = true,
                    IsActive = true
                };

                string randomPassword = GenerateTemporaryPassword();

                var result = await _userManager.CreateAsync(user, randomPassword);
                if(!result.Succeeded)
                {
                        AddErrors(result);
                        _imageStorage.Delete(picturePath);
                        return await ReturnFormAsync(model, cancellationToken);
                }

                var roleResult = await _userManager.AddToRoleAsync(user, SD.Doctor_Role);
                if (!roleResult.Succeeded)
                {
                    AddErrors(roleResult);
                    _imageStorage.Delete(picturePath);
                    return await ReturnFormAsync(model, cancellationToken);
                }


                var doctor = new Doctor
                {
                    UserId = user.Id,
                    SpecializationId = model.SpecializationId!.Value,
                    Bio = Clean(model.Bio),
                    ConsultationFee = model.Price,
                    YearsOfExperience = model.YearsOfExperience
                };

                await _doctorRepository.AddAsync(doctor, cancellationToken);
                await _doctorRepository.CommitAsync(cancellationToken);

                string emailBody = $@"
                <div style='direction: rtl; text-align: right; font-family: Arial;'>
                    <h2>Welcome Dr. {model.Name}</h2>
                    <p>Your account has been created successfully on the clinic management system.</p>
                    <p><strong>Email for login:</strong> {model.Email}</p>
                    <p><strong>Temporary password:</strong> <span style='background-color: #eee; padding: 5px; font-weight: bold;'>{randomPassword}</span></p>
                    <p>Please log in and change your password as soon as possible.</p>
                </div>";

                await _emailSender.SendEmailAsync(model.Email, "Login Information for Your New Account", emailBody);
                await transaction.CommitAsync(cancellationToken);

                TempData["success-notification"] =
                   "Doctor added successfully and password sent to their email.";
                return RedirectToAction(nameof(Details), new { id = doctor.Id });
            }
            catch
            {
                _imageStorage.Delete(picturePath);
                throw;
            }
        }

        // ------------------------------------------------------------------ Edit
        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var doctor = await GetDoctorAsync(id, tracked: false, cancellationToken);
            if (doctor is null)
                return NotFound();

            var model = new DoctorFormVM
            {
                Id = doctor.Id,
                Name = doctor.User.Name,
                Email = doctor.User.Email ?? string.Empty,
                PhoneNumber = doctor.User.PhoneNumber ?? string.Empty,
                SpecializationId = doctor.SpecializationId,
                Price = doctor.ConsultationFee,
                YearsOfExperience = doctor.YearsOfExperience,
                Bio = doctor.Bio,
                CurrentPicture = doctor.User.ProfilePicture
            };

            await FillSpecializationsAsync(model.Specializations, cancellationToken);
            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(5_000_000)]
        public async Task<IActionResult> Edit(DoctorFormVM model, CancellationToken cancellationToken)
        {
            ModelState.Remove(nameof(model.Email));

            var doctor = await GetDoctorAsync(model.Id, tracked: true, cancellationToken);
            if (doctor is null)
                return NotFound();

            model.Email = doctor.User.Email ?? string.Empty;
            model.CurrentPicture = doctor.User.ProfilePicture;

            var picture = model.NewPicture is { Length: > 0 } ? model.NewPicture : null;
            await ValidatePictureAsync(model, picture, cancellationToken);
            await ValidateSpecializationAsync(model, cancellationToken);

            if (!ModelState.IsValid)
                return await ReturnFormAsync(model, cancellationToken);

            model.PhoneNumber = NormalizeEgyptianPhoneNumber(model.PhoneNumber);

            var user = doctor.User;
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

                doctor.SpecializationId = model.SpecializationId!.Value;
                doctor.ConsultationFee = model.Price;
                doctor.YearsOfExperience = model.YearsOfExperience;
                doctor.Bio = Clean(model.Bio);

                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded)
                {
                    _imageStorage.Delete(newPicture);
                    AddErrors(result);
                    return await ReturnFormAsync(model, cancellationToken);
                }

                userSaved = true;

                await _doctorRepository.CommitAsync(cancellationToken);
            }
            catch
            {
                if (!userSaved)
                    _imageStorage.Delete(newPicture);
                throw;
            }

            if (!string.Equals(oldPicture, user.ProfilePicture, StringComparison.Ordinal))
                _imageStorage.Delete(oldPicture);

            TempData["success-notification"] = "The doctor has been updated.";
            return RedirectToAction(nameof(Details), new { id = doctor.Id });
        }

        // ------------------------------------------------------------------ Deactivate / Activate (instead of Delete)
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(int id, CancellationToken cancellationToken)
        {
            var doctor = await GetDoctorAsync(id, tracked: true, cancellationToken);
            if (doctor is null)
                return NotFound();

            if (!doctor.User.IsActive)
                return RedirectToAction(nameof(Details), new { id });

            var upcomingAppointments = await UpcomingAsync(doctor.Id, cancellationToken);
            int upcomingCount = upcomingAppointments.Count();

            if(upcomingCount > 0)
            {
                var emailTasks = new List<Task>();
                foreach (var appt in upcomingAppointments)
                {
                    appt.Status = Status.Cancelled;
                    if (appt.Patient?.User != null && !string.IsNullOrWhiteSpace(appt.Patient.User.Email))
                    {
                        var patientName = appt.Patient.User.Name;
                        var patientEmail = appt.Patient.User.Email;
                        var dateStr = appt.AppointmentDate.ToString("dddd, MMM dd, yyyy");

                        var subject = "Important: Appointment Cancellation Notice";
                        var message = $@"
                    <div style='font-family: Arial, sans-serif; color: #333;'>
                        <h3>Dear {patientName},</h3>
                        <p>We sincerely apologize, but your upcoming appointment scheduled for <strong>{dateStr}</strong> has been cancelled due to unforeseen changes in the doctor's schedule.</p>
                        <p>Please log in to your account or contact the clinic reception to book a new appointment at your earliest convenience.</p>
                        <br/>
                        <p>We appreciate your understanding.<br/>Best regards,<br/>Clinic Administration</p>
                    </div>";

                        emailTasks.Add(_emailSender.SendEmailAsync(patientEmail, subject, message));
                    }
                }
                if (emailTasks.Any())
                {
                    await Task.WhenAll(emailTasks);
                }
                await _appointmentRepository.CommitAsync(cancellationToken);
            }

            doctor.User.IsActive = false;
            var result = await _userManager.UpdateAsync(doctor.User);
            if (!result.Succeeded)
            {
                TempData["error-notification"] = "The doctor could not be deactivated.";
                return RedirectToAction(nameof(Details), new { id });
            }

            await _userManager.UpdateSecurityStampAsync(doctor.User);

            TempData["success-notification"] = upcomingCount > 0
                ? $"The doctor has been deactivated, and {upcomingCount} upcoming appointment(s) have been automatically cancelled and patients were notified."
                : "The doctor has been deactivated.";

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Activate(int id, CancellationToken cancellationToken)
        {
            var doctor = await GetDoctorAsync(id, tracked: true, cancellationToken);
            if (doctor is null)
                return NotFound();

            if (doctor.User.IsActive)
                return RedirectToAction(nameof(Details), new { id });

            doctor.User.IsActive = true;
            var result = await _userManager.UpdateAsync(doctor.User);

            TempData[result.Succeeded ? "success-notification" : "error-notification"] =
                result.Succeeded ? "The doctor has been activated." : "The doctor could not be activated.";

            return RedirectToAction(nameof(Details), new { id });
        }

        // ------------------------------------------------------------------ Reset password
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> ResetPassword(int id, CancellationToken cancellationToken)
        {
            var doctor = await GetDoctorAsync(id, tracked: false, cancellationToken);
            if (doctor is null)
                return NotFound();

            var user = doctor.User;

            string newPassword = GenerateTemporaryPassword();

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var result = await _userManager.ResetPasswordAsync(user, token, newPassword);

            if (!result.Succeeded)
            {
                TempData["error-notification"] = string.Join(" ", result.Errors.Select(e => e.Description));
                return RedirectToAction(nameof(Details), new { id });
            }

            await _userManager.SetLockoutEndDateAsync(user, null);
            await _userManager.ResetAccessFailedCountAsync(user);

            var subject = "Clinic Management System - Password Reset";
            var message = $@"
        <div style='font-family: Arial, sans-serif; color: #333;'>
            <h3>Hello Dr. {user.Name},</h3>
            <p>Your password has been securely reset by the system administrator.</p>
            <p>Your new temporary password is: <strong style='font-size: 18px; color: #d9534f;'>{newPassword}</strong></p>
            <p>For your security, please log in and change this password immediately from your profile settings.</p>
            <br/>
            <p>Best regards,<br/>Clinic Administration</p>
        </div>";

            await _emailSender.SendEmailAsync(user.Email!, subject, message);

            TempData["success-notification"] = "The password has been securely reset and emailed to the doctor.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // ------------------------------------------------------------------ helpers
        private Task<Doctor?> GetDoctorAsync(int id, bool tracked, CancellationToken cancellationToken) =>
            _doctorRepository.GetOneAsync(
                d => d.Id == id,
                include: query => query.Include(d => d.User).Include(d => d.Specialization),
                tracked: tracked,
                cancellationToken: cancellationToken);

        private async Task<IEnumerable<Appointment>> UpcomingAsync(int doctorId, CancellationToken cancellationToken)
        {
            var now = _clock.ClinicNow;
            var today = DateOnly.FromDateTime(now);

            var candidates = await _appointmentRepository.GetAsync(
                a => a.DoctorId == doctorId
                     && a.AppointmentDate >= today
                     && (a.Status == Status.Pending || a.Status == Status.Confirmed),
                include: query => query.Include(a => a.Patient).ThenInclude(p => p.User),
                tracked: true,
                cancellationToken: cancellationToken);

            return candidates;
        }

        private async Task ValidatePictureAsync(DoctorFormVM model, IFormFile? picture, CancellationToken cancellationToken)
        {
            if (picture is null)
                return;

            var error = await _imageStorage.ValidateAsync(picture, cancellationToken);
            if (error is not null)
                ModelState.AddModelError(nameof(model.NewPicture), error);
        }

        // The id comes from a form, so check that the specialization really exists
        private async Task ValidateSpecializationAsync(DoctorFormVM model, CancellationToken cancellationToken)
        {
            if (model.SpecializationId is null)
                return;   // [Required] already reported it

            var exists = await _specializationRepository.GetOneAsync(
                s => s.Id == model.SpecializationId.Value, tracked: false, cancellationToken: cancellationToken);

            if (exists is null)
                ModelState.AddModelError(nameof(model.SpecializationId), "Please choose a valid specialization.");
        }

        private async Task<IActionResult> ReturnFormAsync(DoctorFormVM model, CancellationToken cancellationToken)
        {
            await FillSpecializationsAsync(model.Specializations, cancellationToken);
            return View(model);
        }

        private async Task FillSpecializationsAsync(List<SelectListItem> target, CancellationToken cancellationToken)
        {
            var specializations = await _specializationRepository.GetAsync(
                orderBy: query => query.OrderBy(s => s.Name),
                tracked: false,
                cancellationToken: cancellationToken);

            target.Clear();
            target.AddRange(specializations.Select(s => new SelectListItem(s.Name, s.Id.ToString())));
        }

        private string NormalizeEgyptianPhoneNumber(string? phoneNumber)
        {
            if (string.IsNullOrWhiteSpace(phoneNumber))
                return phoneNumber ?? string.Empty;

            if (phoneNumber.StartsWith("+20"))
                return "0" + phoneNumber.Substring(3);

            if (phoneNumber.StartsWith("0020"))
                return "0" + phoneNumber.Substring(4);

            return phoneNumber;
        }

        private static string GenerateTemporaryPassword(int length = 12)
        {
            const string upper = "ABCDEFGHJKLMNPQRSTUVWXYZ";
            const string lower = "abcdefghijkmnopqrstuvwxyz";
            const string digits = "23456789";
            const string symbols = "!@#$%*?_-";
            const string all = upper + lower + digits + symbols;

            var chars = new char[length];
            chars[0] = upper[RandomNumberGenerator.GetInt32(upper.Length)];
            chars[1] = lower[RandomNumberGenerator.GetInt32(lower.Length)];
            chars[2] = digits[RandomNumberGenerator.GetInt32(digits.Length)];
            chars[3] = symbols[RandomNumberGenerator.GetInt32(symbols.Length)];

            for (var i = 4; i < length; i++)
            {
                chars[i] = all[RandomNumberGenerator.GetInt32(all.Length)];
            }

            RandomNumberGenerator.Shuffle(chars.AsSpan());
            return new string(chars);
        }

        private void AddErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
        }

        private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}
