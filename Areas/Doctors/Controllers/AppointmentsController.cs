using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Clinic_Management_System.Areas.Doctors.Controllers
{
    [Area("Doctors")]
    [Authorize(Roles = SD.Doctor_Role)]
    public class AppointmentsController : Controller
    {
        private const int PageSize = 10;

        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IClock _clock;

        public AppointmentsController(IRepository<Appointment> appointmentRepository, IClock clock)
        {
            _appointmentRepository = appointmentRepository;
            _clock = clock;
        }
        private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

        public async Task<IActionResult> Index(string? filter, string? status, string? search, int page = 1, CancellationToken cancellationToken = default)
        {
            filter = filter?.ToLowerInvariant() switch
            {
                "upcoming" => "upcoming",
                "past" => "past",
                _ => "today"
            };

            Status? statusFilter = null;
            if (Enum.TryParse<Status>(status, ignoreCase: true, out var parsedStatus) && Enum.IsDefined(parsedStatus))
                statusFilter = parsedStatus;

            var term = search?.Trim() ?? string.Empty;
            var userId = CurrentUserId;
            var today = _clock.ClinicToday;

            var baseQuery = _appointmentRepository.Query()
                .Where(a => a.Doctor.UserId == userId
                         && (statusFilter == null || a.Status == statusFilter)
                         && (term == "" || a.Patient.User.Name.Contains(term)));

            var todayQuery = baseQuery.Where(a => a.AppointmentDate == today);
            var upcomingQuery = baseQuery.Where(a => a.AppointmentDate > today);
            var pastQuery = baseQuery.Where(a => a.AppointmentDate < today);

            var todayCount = await todayQuery.CountAsync(cancellationToken);
            var upcomingCount = await upcomingQuery.CountAsync(cancellationToken);
            var pastCount = await pastQuery.CountAsync(cancellationToken);

            var (selectedQuery, selectedCount) = filter switch
            {
                "upcoming" => (upcomingQuery.OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime), upcomingCount),
                "past" => (pastQuery.OrderByDescending(a => a.AppointmentDate).ThenByDescending(a => a.AppointmentTime), pastCount),
                _ => (todayQuery.OrderBy(a => a.AppointmentTime), todayCount)
            };

            var totalPages = Math.Max(1, (int)Math.Ceiling(selectedCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var items = new List<DoctorAppointmentVM>();

            if (selectedCount > 0)
            {
                var now = _clock.ClinicNow;

                var rows = await selectedQuery
                    .Skip((page - 1) * PageSize)
                    .Take(PageSize)
                    .Select(a => new
                    {
                        a.Id,
                        a.AppointmentDate,
                        a.AppointmentTime,
                        a.Status,
                        a.ReasonForVisit,
                        PatientName = a.Patient.User.Name,
                        HasMedicalRecord = a.MedicalRecord != null
                    })
                    .ToListAsync(cancellationToken);


                items = rows.Select(r =>
                {
                    var startsAt = r.AppointmentDate.ToDateTime(r.AppointmentTime);

                    return new DoctorAppointmentVM
                    {
                        Id = r.Id,
                        StartsAt = startsAt,
                        PatientName = r.PatientName,
                        ReasonForVisit = r.ReasonForVisit,
                        Status = r.Status.ToString(),
                        CanConfirm = DoctorAppointmentRules.CanConfirm(r.Status, startsAt, now),
                        CanWriteRecord = DoctorAppointmentRules.CanWriteRecord(r.Status, startsAt, r.HasMedicalRecord, now)
                    };
                }).ToList();
            }
                var doctorAppointmentsIndexVM = new DoctorAppointmentsIndexVM
                {
                    Filter = filter,
                    StatusFilter = statusFilter?.ToString(),
                    Search = term == "" ? null : term,
                    Page = page,
                    TotalPages = totalPages,
                    TodayCount = todayCount,
                    UpcomingCount = upcomingCount,
                    PastCount = pastCount,
                    StatusOptions = Enum.GetNames<Status>().ToList(),
                    Items = items
                };

                return View(doctorAppointmentsIndexVM);
            
        }

        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var appointment = await _appointmentRepository.GetOneAsync(
                a => a.Id == id && a.Doctor.UserId == CurrentUserId,
                include: query => query.Include(a => a.Patient).ThenInclude(p => p.User)
                                       .Include(a => a.MedicalRecord),
                tracked: false,
                cancellationToken: cancellationToken);

            if (appointment is null)
                return NotFound();

            var patient = appointment.Patient;

            var doctorAppointmentDetailsVM = new DoctorAppointmentDetailsVM
            {
                Id = appointment.Id,
                StartsAt = AppointmentRules.StartsAt(appointment),
                Status = appointment.Status.ToString(),
                ReasonForVisit = appointment.ReasonForVisit,

                PatientName = patient.User.Name,
                PatientPhone = patient.User.PhoneNumber,
                PatientAge = AgeOf(patient.DateOfBirth),
                PatientGender = patient.Gender.ToString(),
                PatientBloodType = patient.BloodType,

                CanConfirm = DoctorAppointmentRules.CanConfirm(appointment, _clock.ClinicNow),
                CanCancel = DoctorAppointmentRules.CanCancel(appointment, _clock.ClinicNow),
                CanMarkNoShow = DoctorAppointmentRules.CanMarkNoShow(appointment, _clock.ClinicNow),
                CanWriteRecord = DoctorAppointmentRules.CanWriteRecord(appointment, _clock.ClinicNow),

                MedicalRecordId = appointment.MedicalRecord?.Id
            };

            return View(doctorAppointmentDetailsVM);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Confirm(int id, string? returnUrl, CancellationToken cancellationToken) =>
            TransitionAsync(id, a => DoctorAppointmentRules.CanConfirm(a, _clock.ClinicNow), Status.Confirmed,
                "The appointment has been confirmed.",
                "This appointment can't be confirmed (it must be Pending and still in the future).",
                returnUrl, cancellationToken);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> Cancel(int id, string? returnUrl, CancellationToken cancellationToken) =>
            TransitionAsync(id, a => DoctorAppointmentRules.CanCancel(a, _clock.ClinicNow), Status.Cancelled,
                "The appointment has been cancelled.",
                "This appointment can't be cancelled (it must be Pending or Confirmed and still in the future).",
                returnUrl, cancellationToken);

        [HttpPost]
        [ValidateAntiForgeryToken]
        public Task<IActionResult> NoShow(int id, string? returnUrl, CancellationToken cancellationToken) =>
            TransitionAsync(id, a => DoctorAppointmentRules.CanMarkNoShow(a, _clock.ClinicNow), Status.NoShow,
                "The appointment was marked as No Show.",
                "Only a Confirmed appointment whose time has started can be marked as No Show.",
                returnUrl, cancellationToken);


        // ------------------------------------------------------------------ 
        private async Task<IActionResult> TransitionAsync(
            int id,
            Func<Appointment, bool> isAllowed,
            Status newStatus,
            string successMessage,
            string notAllowedMessage,
            string? returnUrl,
            CancellationToken cancellationToken)
        {
            // tracked: true because we modify it. Someone else's appointment id gives 404.
            var appointment = await _appointmentRepository.GetOneAsync(
                a => a.Id == id && a.Doctor.UserId == CurrentUserId,
                include: query => query.Include(a => a.MedicalRecord),
                tracked: true,
                cancellationToken: cancellationToken);

            if (appointment is null)
                return NotFound();

            // The guard: a hand-made POST can't push an appointment through a transition that is not allowed
            if (!isAllowed(appointment))
            {
                TempData["error-notification"] = notAllowedMessage;
                return RedirectBack(returnUrl, id);
            }

            appointment.Status = newStatus;
            await _appointmentRepository.CommitAsync(cancellationToken);

            TempData["success-notification"] = successMessage;
            return RedirectBack(returnUrl, id);
        }

        // Back to the list the user came from (keeps filter/page), only if it is a local URL - otherwise to Details
        private IActionResult RedirectBack(string? returnUrl, int id) =>
            !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction(nameof(Details), new { id });

        // ASSUMPTION: Patient.DateOfBirth is a DateOnly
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
