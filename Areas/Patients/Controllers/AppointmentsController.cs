using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.RateLimiting;
using System.Globalization;
using System.Security.Claims;

namespace Clinic_Management_System.Areas.Patients.Controllers
{
    [Area("Patients")]
    [Authorize(Roles = SD.Patient_Role)]
    public class AppointmentsController : Controller
    {
        private const int PageSize = 10;

        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<Patient> _patientRepository;
        private readonly IRepository<Doctor> _doctorRepository;
        private readonly IRepository<Specialization> _specializationRepository;
        private readonly IAppointmentService _appointmentService;
        private readonly IClock _clock;

        public AppointmentsController(
            IRepository<Appointment> appointmentRepository,
            IRepository<Patient> patientRepository,
            IRepository<Doctor> doctorRepository,
            IRepository<Specialization> specializationRepository,
            IAppointmentService appointmentService,
            IClock clock)
        {
            _appointmentRepository = appointmentRepository;
            _patientRepository = patientRepository;
            _doctorRepository = doctorRepository;
            _specializationRepository = specializationRepository;
            _appointmentService = appointmentService;
            _clock = clock;
        }

        private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

        public async Task<IActionResult> Index(CancellationToken cancellationToken, string filter = "upcoming", int page = 1)
        {
            filter = filter?.ToLowerInvariant() switch
            {
                "past" => "past",
                "cancelled" => "cancelled",
                _ => "upcoming"
            };

            var now = _clock.ClinicNow;
            var today = DateOnly.FromDateTime(now);
            var currentTime = TimeOnly.FromDateTime(now);

            var baseQuery = _appointmentRepository.Query()
                .Where(a => a.Patient.UserId == CurrentUserId);

            var cancelledQuery = baseQuery.Where(a => a.Status == Status.Cancelled);

            var upcomingQuery = baseQuery.Where(a =>
                (a.Status == Status.Pending || a.Status == Status.Confirmed)
                && (a.AppointmentDate > today || (a.AppointmentDate == today && a.AppointmentTime >= currentTime)));

            var pastQuery = baseQuery.Where(a =>
                a.Status != Status.Cancelled
                && ((a.Status != Status.Pending && a.Status != Status.Confirmed)
                    || a.AppointmentDate < today
                    || (a.AppointmentDate == today && a.AppointmentTime < currentTime)));

            var upcomingCount = await upcomingQuery.CountAsync(cancellationToken);
            var pastCount = await pastQuery.CountAsync(cancellationToken);
            var cancelledCount = await cancelledQuery.CountAsync(cancellationToken);

            var (selectedQuery, selectedCount) = filter switch
            {
                "past" => (pastQuery.OrderByDescending(a => a.AppointmentDate).ThenByDescending(a => a.AppointmentTime), pastCount),
                "cancelled" => (cancelledQuery.OrderByDescending(a => a.AppointmentDate).ThenByDescending(a => a.AppointmentTime), cancelledCount),
                _ => (upcomingQuery.OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime), upcomingCount)
            };

            var totalPages = Math.Max(1, (int)Math.Ceiling(selectedCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var pagedItems = selectedCount == 0
        ? new List<Appointment>()
        : await selectedQuery
            .Include(a => a.Doctor).ThenInclude(d => d.User)
            .Include(a => a.Doctor).ThenInclude(d => d.Specialization)
            .Skip((page - 1) * PageSize)
            .Take(PageSize)
            .ToListAsync(cancellationToken);

            var appointmentsIndexVM = new AppointmentsIndexVM
            {
                Filter = filter,
                Page = page,
                TotalPages = totalPages,
                UpcomingCount = upcomingCount,
                PastCount = pastCount,
                CancelledCount = cancelledCount,
                Items = pagedItems.Select(ToListItem).ToList()
            };

            return View(appointmentsIndexVM);
        }

        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var appointment = await _appointmentRepository.GetOneAsync(
                a => a.Id == id && a.Patient.UserId == CurrentUserId,
                include: q => q.Include(a => a.Doctor).ThenInclude(d => d.User)
                               .Include(a => a.Doctor).ThenInclude(d => d.Specialization)
                               .Include(a => a.MedicalRecord),
                tracked: false,
                cancellationToken: cancellationToken);

            if (appointment is null)
                return NotFound();

            var appointmentDetailsVM = new AppointmentDetailsVM
            {
                Id = appointment.Id,
                StartsAt = AppointmentRules.StartsAt(appointment),
                DoctorName = appointment.Doctor.User.Name,
                SpecializationName = appointment.Doctor.Specialization.Name,
                Status = appointment.Status.ToString(),
                ReasonForVisit = appointment.ReasonForVisit,
                CanCancel = AppointmentRules.CanCancel(appointment, _clock.ClinicNow),
                MedicalRecordId = appointment.MedicalRecord?.Id
            };

            return View(appointmentDetailsVM);
        }

        
        [HttpGet]
        public async Task<IActionResult> Create(int? doctorId, CancellationToken cancellationToken)
        {
            var bookAppointmentVM = new BookAppointmentVM();

            if (doctorId.HasValue)
            {
                var doctor = await _doctorRepository.GetOneAsync(d => d.Id == doctorId.Value && d.User.IsActive, tracked: false, cancellationToken: cancellationToken);
                if (doctor is not null)
                {
                    bookAppointmentVM.DoctorId = doctor.Id;
                    bookAppointmentVM.SpecializationId = doctor.SpecializationId;
                }
            }

            await PopulateSpecializationsAsync(bookAppointmentVM, cancellationToken);
            return View(bookAppointmentVM);
        }

        [HttpGet]
        public async Task<IActionResult> GetDoctors(int specializationId, CancellationToken cancellationToken)
        {
            var doctors = await _doctorRepository.GetAsync(
                d => d.SpecializationId == specializationId && d.User.IsActive,
                include: q => q.Include(d => d.User),
                orderBy: q => q.OrderBy(d => d.User.Name),
                tracked: false,
                cancellationToken: cancellationToken);

            return Json(doctors.Select(d => new { id = d.Id, name = d.User.Name }));
        }

        [HttpGet]
        public async Task<IActionResult> GetAvailableSlots(int doctorId, DateOnly date, CancellationToken cancellationToken)
        {
            var doctor = await _doctorRepository.GetOneAsync(d => d.Id == doctorId && d.User.IsActive, tracked: false, cancellationToken: cancellationToken);
            if (doctor is null || !AppointmentRules.IsBookableDate(date, _clock.ClinicToday))
                return Json(Array.Empty<object>());

            var slots = await _appointmentService.GetAvailableSlotsAsync(doctorId, date, cancellationToken);

            return Json(slots.Select(t => new
            {
                value = t.ToString("HH:mm", CultureInfo.InvariantCulture),
                text = t.ToString("hh:mm tt", CultureInfo.InvariantCulture)
            }));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [EnableRateLimiting("booking")]
        public async Task<IActionResult> Create(BookAppointmentVM bookAppointmentVM, CancellationToken cancellationToken)
        {
            if (ModelState.IsValid)
            {
                var date = bookAppointmentVM.Date!.Value;
                var time = bookAppointmentVM.Time!.Value;

                if (!AppointmentRules.IsBookableDate(date, _clock.ClinicToday))
                {
                    ModelState.AddModelError(nameof(bookAppointmentVM.Date), $"Please choose a date within the next {AppointmentRules.MaxDaysAhead} days.");
                }
                else
                {
                    var slots = await _appointmentService.GetAvailableSlotsAsync(bookAppointmentVM.DoctorId!.Value, date, cancellationToken);
                    if (!slots.Contains(time))
                        ModelState.AddModelError(nameof(bookAppointmentVM.Time), "This time is no longer available. Please choose another one.");
                }
            }

            var doctor = await _doctorRepository.GetOneAsync(
                d => d.Id == bookAppointmentVM.DoctorId!.Value && d.User.IsActive, tracked: false, cancellationToken: cancellationToken);
            if (doctor is null)
            {
                ModelState.AddModelError(nameof(bookAppointmentVM.DoctorId), "This doctor is not available for booking.");
                await PopulateSpecializationsAsync(bookAppointmentVM, cancellationToken);
                return View(bookAppointmentVM);
            }

                if (!ModelState.IsValid)
            {
                await PopulateSpecializationsAsync(bookAppointmentVM, cancellationToken);
                return View(bookAppointmentVM);
            }

            var patient = await _patientRepository.GetOneAsync(p => p.UserId == CurrentUserId, tracked: false, cancellationToken: cancellationToken);
            if (patient is null)
                return Forbid();

            var appointment = new Appointment
            {
                PatientId = patient.Id,
                DoctorId = bookAppointmentVM.DoctorId!.Value,
                AppointmentDate = bookAppointmentVM.Date!.Value,
                AppointmentTime = bookAppointmentVM.Time!.Value,
                Status = Status.Pending,
                ReasonForVisit = string.IsNullOrWhiteSpace(bookAppointmentVM.ReasonForVisit) ? null : bookAppointmentVM.ReasonForVisit.Trim(),
                Fee = doctor.ConsultationFee
            };

            try
            {
                await _appointmentRepository.AddAsync(appointment, cancellationToken);
                await _appointmentRepository.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(bookAppointmentVM.Time), "Sorry, this time was just booked by someone else. Please choose another one.");
                await PopulateSpecializationsAsync(bookAppointmentVM, cancellationToken);
                return View(bookAppointmentVM);
            }

            TempData["success-notification"] = "Your appointment has been booked. The clinic will confirm it soon.";
            return RedirectToAction(nameof(Details), new { id = appointment.Id });
        }
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, CancellationToken cancellationToken)
        {
            // tracked: true because we modify the entity. Same ownership check as Details.
            var appointment = await _appointmentRepository.GetOneAsync(
                a => a.Id == id && a.Patient.UserId == CurrentUserId,
                tracked: true,
                cancellationToken: cancellationToken);

            if (appointment is null)
                return NotFound();

            if (!AppointmentRules.CanCancel(appointment, _clock.ClinicNow))
            {
                TempData["error-notification"] =
                    $"This appointment can't be cancelled. Cancellation is only allowed up to {AppointmentRules.CancellationWindowHours} hours before the visit.";
                return RedirectToAction(nameof(Details), new { id });
            }

            // We never delete the row: the admin needs it for the statistics
            appointment.Status = Status.Cancelled;
            await _appointmentRepository.CommitAsync(cancellationToken);

            TempData["success-notification"] = "Your appointment has been cancelled.";
            return RedirectToAction(nameof(Index), new { filter = "cancelled" });
        }

        // ------------------------------------------------------------------ helpers
        private async Task PopulateSpecializationsAsync(BookAppointmentVM bookAppointmentVM, CancellationToken cancellationToken)
        {
            var specializations = await _specializationRepository.GetAsync(
                orderBy: q => q.OrderBy(s => s.Name),
                tracked: false,
                cancellationToken: cancellationToken);

            bookAppointmentVM.Specializations = specializations
                .Select(s => new SelectListItem(s.Name, s.Id.ToString()))
                .ToList();
        }

        private AppointmentListItemVM ToListItem(Appointment a) => new()
        {
            Id = a.Id,
            StartsAt = AppointmentRules.StartsAt(a),
            DoctorName = a.Doctor.User.Name,
            SpecializationName = a.Doctor.Specialization.Name,
            Status = a.Status.ToString(),
            CanCancel = AppointmentRules.CanCancel(a, _clock.ClinicNow)
        };

    }
}
