using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;

namespace Clinic_Management_System.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = $"{SD.Super_Admin_Role},{SD.Admin_Role}")]
    public class AppointmentsController : Controller
    {
        private const int PageSize = 15;

        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<Doctor> _doctorRepository;
        private readonly IRepository<Specialization> _specializationRepository;
        private readonly ApplicationDbContext _context;
        private readonly IClock _clock;

        public AppointmentsController(
            IRepository<Appointment> appointmentRepository,
            IRepository<Doctor> doctorRepository,
            IRepository<Specialization> specializationRepository,
            ApplicationDbContext context,
            IClock clock)
        {
            _appointmentRepository = appointmentRepository;
            _doctorRepository = doctorRepository;
            _specializationRepository = specializationRepository;
            _context = context;
            _clock = clock;
        }

        // ------------------------------------------------------------------ Index
        public async Task<IActionResult> Index(
            string? search, string? status, int? doctorId, int? specializationId,
            DateOnly? dateFrom, DateOnly? dateTo, int page = 1,
            CancellationToken cancellationToken = default)
        {
            var term = search?.Trim() ?? string.Empty;

            Status? statusFilter = null;
            if (Enum.TryParse<Status>(status, ignoreCase: true, out var parsedStatus) && Enum.IsDefined(parsedStatus))
                statusFilter = parsedStatus;

            IQueryable<Appointment> query = _context.Appointments.AsNoTracking();

            if (statusFilter.HasValue)
                query = query.Where(a => a.Status == statusFilter.Value);

            if (doctorId.HasValue)
                query = query.Where(a => a.DoctorId == doctorId.Value);

            if (specializationId.HasValue)
                query = query.Where(a => a.Doctor.SpecializationId == specializationId.Value);

            if (dateFrom.HasValue)
                query = query.Where(a => a.AppointmentDate >= dateFrom.Value);

            if (dateTo.HasValue)
                query = query.Where(a => a.AppointmentDate <= dateTo.Value);

            if (term != "")
                query = query.Where(a => a.Patient.User.Name.Contains(term) || a.Doctor.User.Name.Contains(term));

            var totalCount = await query.CountAsync(cancellationToken);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var rows = await query
                .OrderByDescending(a => a.AppointmentDate)
                .ThenByDescending(a => a.AppointmentTime)
                .Skip((page - 1) * PageSize)
                .Take(PageSize)
                .Select(a => new
                {
                    a.Id,
                    a.AppointmentDate,
                    a.AppointmentTime,
                    PatientName = a.Patient.User.Name,
                    DoctorName = a.Doctor.User.Name,
                    SpecializationName = a.Doctor.Specialization.Name,
                    a.Status,
                    a.Fee
                })
                .ToListAsync(cancellationToken);

            var model = new AdminAppointmentsIndexVM
            {
                Search = term == "" ? null : term,
                Status = statusFilter?.ToString(),
                DoctorId = doctorId,
                SpecializationId = specializationId,
                DateFrom = dateFrom,
                DateTo = dateTo,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                StatusOptions = Enum.GetNames<Status>().ToList(),
                Items = rows.Select(r => new AdminAppointmentListItemVM
                {
                    Id = r.Id,
                    StartsAt = r.AppointmentDate.ToDateTime(r.AppointmentTime),
                    PatientName = r.PatientName,
                    DoctorName = r.DoctorName,
                    SpecializationName = r.SpecializationName,
                    Status = r.Status.ToString(),
                    Fee = r.Fee,
                    CanCancel = CanCancel(r.Status, r.AppointmentDate, r.AppointmentTime)
                }).ToList()
            };

            await FillFilterListsAsync(model, cancellationToken);
            return View(model);
        }

        // ------------------------------------------------------------------ Details
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var appointment = await _appointmentRepository.GetOneAsync(
                a => a.Id == id,
                include: query => query.Include(a => a.Patient).ThenInclude(p => p.User)
                                       .Include(a => a.Doctor).ThenInclude(d => d.User)
                                       .Include(a => a.Doctor).ThenInclude(d => d.Specialization),
                tracked: false,
                cancellationToken: cancellationToken);

            if (appointment is null)
                return NotFound();

            var model = new AdminAppointmentDetailsVM
            {
                Id = appointment.Id,
                StartsAt = AppointmentRules.StartsAt(appointment),
                Status = appointment.Status.ToString(),
                Fee = appointment.Fee,
                CanCancel = CanCancel(appointment),

                PatientId = appointment.PatientId,
                PatientName = appointment.Patient.User.Name,
                PatientPhone = appointment.Patient.User.PhoneNumber,

                DoctorId = appointment.DoctorId,
                DoctorName = appointment.Doctor.User.Name,
                SpecializationName = appointment.Doctor.Specialization.Name
            };

            return View(model);
        }

        // ------------------------------------------------------------------ Cancel
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Cancel(int id, string? returnUrl, CancellationToken cancellationToken)
        {
            var appointment = await _appointmentRepository.GetOneAsync(a => a.Id == id, tracked: true, cancellationToken: cancellationToken);
            if (appointment is null)
                return NotFound();

            if (!CanCancel(appointment))
            {
                TempData["error-notification"] = "Only a Pending or Confirmed appointment that hasn't started yet can be cancelled.";
                return RedirectBack(returnUrl, id);
            }

            appointment.Status = Status.Cancelled;
            await _appointmentRepository.CommitAsync(cancellationToken);

            TempData["success-notification"] = "The appointment has been cancelled.";
            return RedirectBack(returnUrl, id);
        }

        // ------------------------------------------------------------------ helpers
        private IActionResult RedirectBack(string? returnUrl, int id) =>
            !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
                ? LocalRedirect(returnUrl)
                : RedirectToAction(nameof(Details), new { id });

        private async Task FillFilterListsAsync(AdminAppointmentsIndexVM model, CancellationToken cancellationToken)
        {
            var doctors = await _doctorRepository.GetAsync(
                include: query => query.Include(d => d.User),
                orderBy: query => query.OrderBy(d => d.User.Name),
                tracked: false,
                cancellationToken: cancellationToken);

            model.Doctors = doctors
                .Select(d => new SelectListItem(d.User.IsActive ? d.User.Name : $"{d.User.Name} (inactive)", d.Id.ToString()))
                .ToList();

            var specializations = await _specializationRepository.GetAsync(
                orderBy: query => query.OrderBy(s => s.Name),
                tracked: false,
                cancellationToken: cancellationToken);

            model.Specializations = specializations
                .Select(s => new SelectListItem(s.Name, s.Id.ToString()))
                .ToList();
        }

        private bool CanCancel(Appointment a) =>
            CanCancel(a.Status, a.AppointmentDate, a.AppointmentTime);

        private bool CanCancel(Status status, DateOnly date, TimeOnly time) =>
            (status == Status.Pending || status == Status.Confirmed)
            && date.ToDateTime(time) > _clock.ClinicNow;
    }
}
