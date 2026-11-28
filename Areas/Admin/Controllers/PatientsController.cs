using Clinic_Management_System.Services;
using Mapster;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Identity.UI.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;

namespace Clinic_Management_System.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = $"{SD.Super_Admin_Role},{SD.Admin_Role}")]
    public class PatientsController : Controller
    {
        private const int PageSize = 10;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IRepository<Patient> _patientRepository;
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IEmailSender _emailSender;
        private readonly IClock _clock;

        public PatientsController(
            UserManager<ApplicationUser> userManager,
            IRepository<Patient> patientRepository,
            IRepository<Appointment> appointmentRepository,
            IEmailSender emailSender,
            IClock clock)
        {
            _userManager = userManager;
            _patientRepository = patientRepository;
            _appointmentRepository = appointmentRepository;
            _emailSender = emailSender;
            _clock = clock;
        }

        // ------------------------------------------------------------------ Index
        public async Task<IActionResult> Index(string? search, string? status, int page = 1, CancellationToken cancellationToken = default)
        {
            var term = search?.Trim() ?? string.Empty;

            status = status?.ToLowerInvariant() switch
            {
                "active" => "active",
                "inactive" => "inactive",
                _ => null
            };
            bool? active = status is null ? null : status == "active";

            var (patients, totalCount) = await _patientRepository.GetPagedAsync(
                pageNumber: page,
                pageSize: PageSize,
                expression: p => (active == null || p.User.IsActive == active)
                                 && (term == ""
                                     || p.User.Name.Contains(term)
                                     || p.User.Email!.Contains(term)
                                     || p.User.PhoneNumber!.Contains(term)),
                include: query => query.Include(p => p.User),
                orderBy: query => query.OrderBy(p => p.User.Name),
                tracked: false,
                cancellationToken: cancellationToken);

            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var model = new AdminPatientsIndexVM
            {
                Search = term == "" ? null : term,
                Status = status,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                Items = patients.Select(p => new AdminPatientListItemVM
                {
                    Id = p.Id,
                    Name = p.User.Name,
                    Email = p.User.Email ?? string.Empty,
                    Phone = p.User.PhoneNumber,
                    Age = AgeOf(p.DateOfBirth),
                    Gender = p.Gender.ToString(),
                    CreatedAt = p.User.CreatedAt,
                    IsActive = p.User.IsActive
                }).ToList()
            };

            return View(model);
        }

        // ------------------------------------------------------------------ Details
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var patient = await GetPatientAsync(id, tracked: false, cancellationToken);
            if (patient is null)
                return NotFound();

            var appointments = (await _appointmentRepository.GetAsync(
                a => a.PatientId == id,
                include: query => query.Include(a => a.Doctor).ThenInclude(d => d.User)
                                       .Include(a => a.Doctor).ThenInclude(d => d.Specialization),
                tracked: false,
                cancellationToken: cancellationToken)).ToList();

            var now = _clock.ClinicNow;

            var model = new AdminPatientDetailsVM
            {
                Id = patient.Id,
                Name = patient.User.Name,
                Email = patient.User.Email ?? string.Empty,
                EmailConfirmed = patient.User.EmailConfirmed,
                Phone = patient.User.PhoneNumber,
                DateOfBirth = patient.DateOfBirth,
                Age = AgeOf(patient.DateOfBirth),
                Gender = patient.Gender.ToString(),
                BloodType = patient.BloodType,
                CreatedAt = patient.User.CreatedAt,
                IsActive = patient.User.IsActive,

                TotalAppointments = appointments.Count,
                CompletedAppointments = appointments.Count(a => a.Status == Status.Completed),
                CancelledAppointments = appointments.Count(a => a.Status == Status.Cancelled),
                UpcomingAppointments = appointments.Count(a =>
                    (a.Status == Status.Pending || a.Status == Status.Confirmed) && AppointmentRules.StartsAt(a) >= now),

                Appointments = appointments
                    .OrderByDescending(AppointmentRules.StartsAt)
                    .Select(a => new AdminPatientAppointmentRowVM
                    {
                        Id = a.Id,
                        StartsAt = AppointmentRules.StartsAt(a),
                        DoctorName = a.Doctor.User.Name,
                        SpecializationName = a.Doctor.Specialization.Name,
                        Status = a.Status.ToString()
                    })
                    .ToList()
            };

            return View(model);
        }

        // ------------------------------------------------------------------ Edit
        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var patient = await GetPatientAsync(id, tracked: false, cancellationToken);
            if (patient is null)
                return NotFound();

            return View(new EditPatientProfileVM
            {
                Email = patient.User.Email ?? string.Empty,
                Name = patient.User.Name,
                PhoneNumber = patient.User.PhoneNumber ?? string.Empty,
                DateOfBirth = patient.DateOfBirth,
                Gender = patient.Gender,
                BloodType = patient.BloodType
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(int id, EditPatientProfileVM model, CancellationToken cancellationToken)
        {
            var patient = await GetPatientAsync(id, tracked: true, cancellationToken);
            if (patient is null)
                return NotFound();

            model.Email = patient.User.Email ?? string.Empty;

            if (model.DateOfBirth > _clock.ClinicToday)
                ModelState.AddModelError(nameof(model.DateOfBirth), "Date of birth can't be in the future.");

            if (!ModelState.IsValid)
            {
                return View(model);
            }

            patient.User.Name = model.Name.Trim();
            patient.User.PhoneNumber = model.PhoneNumber.Trim();
            patient.DateOfBirth = model.DateOfBirth;
            patient.Gender = model.Gender;
            patient.BloodType = model.BloodType;

            var result = await _userManager.UpdateAsync(patient.User);
            if (!result.Succeeded)
            {
                foreach (var error in result.Errors)
                    ModelState.AddModelError(string.Empty, error.Description);
                return View(model);
            }

            await _patientRepository.CommitAsync(cancellationToken);

            TempData["success-notification"] = "The patient has been updated.";
            return RedirectToAction(nameof(Details), new { id });
        }

        // ------------------------------------------------------------------ Deactivate / Activate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(int id, CancellationToken cancellationToken)
        {
            var patient = await GetPatientAsync(id, tracked: true, cancellationToken);
            if (patient is null)
                return NotFound();

            if (!patient.User.IsActive)
                return RedirectToAction(nameof(Details), new { id });

            var upcomingAppointments = await UpcomingAsync(patient.Id, cancellationToken);
            int upcomingCount = upcomingAppointments.Count();

            if (upcomingCount > 0)
            {
                var emailTasks = new List<Task>();
                foreach (var appt in upcomingAppointments)
                {
                    appt.Status = Status.Cancelled;

                    if (appt.Doctor?.User != null && !string.IsNullOrWhiteSpace(appt.Doctor.User.Email))
                    {
                        var doctorName = appt.Doctor.User.Name;
                        var doctorEmail = appt.Doctor.User.Email;
                        var dateStr = appt.AppointmentDate.ToString("dddd, MMM dd, yyyy");
                        var timeStr = appt.AppointmentTime.ToString("hh:mm tt");
                        var subject = "Appointment Cancellation Notification";
                        var message = $@"
                    <div style='font-family: Arial, sans-serif; color: #333;'>
                        <h3>Dear Dr. {doctorName},</h3>
                        <p>Please be advised that the appointment scheduled with patient <strong>{patient.User.Name}</strong> on <strong>{dateStr}</strong> at <strong>{timeStr}</strong> has been cancelled.</p>
                        <p>The patient's account has been deactivated by the administration.</p>
                        <br/>
                        <p>Best regards,<br/>Clinic Administration</p>
                    </div>";

                        emailTasks.Add(_emailSender.SendEmailAsync(doctorEmail, subject, message));
                    }
                }

                if (emailTasks.Any())
                {
                    await Task.WhenAll(emailTasks);
                }

                await _appointmentRepository.CommitAsync(cancellationToken);
            }

            patient.User.IsActive = false;
            var result = await _userManager.UpdateAsync(patient.User);
            if (!result.Succeeded)
            {
                TempData["error-notification"] = "The patient could not be deactivated.";
                return RedirectToAction(nameof(Details), new { id });
            }

            await _userManager.UpdateSecurityStampAsync(patient.User);

            TempData["success-notification"] = upcomingCount > 0
                ? $"The patient has been deactivated. {upcomingCount} upcoming appointment(s) were automatically cancelled and doctors were notified."
                : "The patient has been deactivated.";

            return RedirectToAction(nameof(Details), new { id });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Activate(int id, CancellationToken cancellationToken)
        {
            var patient = await GetPatientAsync(id, tracked: true, cancellationToken);
            if (patient is null)
                return NotFound();

            if (patient.User.IsActive)
                return RedirectToAction(nameof(Details), new { id });

            patient.User.IsActive = true;
            var result = await _userManager.UpdateAsync(patient.User);

            TempData[result.Succeeded ? "success-notification" : "error-notification"] =
                result.Succeeded ? "The patient has been activated." : "The patient could not be activated.";

            return RedirectToAction(nameof(Details), new { id });
        }

        // ------------------------------------------------------------------ helpers
        private Task<Patient?> GetPatientAsync(int id, bool tracked, CancellationToken cancellationToken) =>
            _patientRepository.GetOneAsync(
                p => p.Id == id,
                include: query => query.Include(p => p.User),
                tracked: tracked,
                cancellationToken: cancellationToken);

        private async Task<IEnumerable<Appointment>> UpcomingAsync(int patientId, CancellationToken cancellationToken)
        {
            var now = _clock.ClinicNow;
            var today = DateOnly.FromDateTime(now);
            var currentTime = TimeOnly.FromDateTime(now);

            var candidates = await _appointmentRepository.GetAsync(
                a => a.PatientId == patientId
                     && (a.AppointmentDate > today || (a.AppointmentDate == today && a.AppointmentTime >= currentTime))
                     && (a.Status == Status.Pending || a.Status == Status.Confirmed),
                include: query => query.Include(a => a.Doctor).ThenInclude(d => d.User),
                tracked: true,
                cancellationToken: cancellationToken);

            return candidates;
        }

        private int AgeOf(DateOnly dateOfBirth)
        {
            var today = _clock.ClinicToday;
            var age = today.Year - dateOfBirth.Year;
            if (dateOfBirth > today.AddYears(-age))
                age--;
            return age;
        }
    }
}
