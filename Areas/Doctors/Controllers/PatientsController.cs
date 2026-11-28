using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Clinic_Management_System.Areas.Doctors.Controllers
{
    [Area("Doctors")]
    [Authorize(Roles = SD.Doctor_Role)]
    public class PatientsController : Controller
    {
        private const int PageSize = 10;

        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<MedicalRecord> _recordRepository;
        private readonly IClock _clock;

        public PatientsController(
            IRepository<Appointment> appointmentRepository,
            IRepository<MedicalRecord> recordRepository,
            IClock clock)
        {
            _appointmentRepository = appointmentRepository;
            _recordRepository = recordRepository;
            _clock = clock;
        }

        private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

        // ------------------------------------------------------------------ Index
        public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken cancellationToken = default)
        {
            var term = search?.Trim() ?? string.Empty;
            var userId = CurrentUserId;

            var appointments = (await _appointmentRepository.GetAsync(
                a => a.Doctor.UserId == userId
                     && a.Status != Status.Cancelled
                     && (term == "" || a.Patient.User.Name.Contains(term)),
                include: query => query.Include(a => a.Patient).ThenInclude(p => p.User),
                tracked: false,
                cancellationToken: cancellationToken)).ToList();

            var now = _clock.ClinicNow;

            var patients = appointments
                .GroupBy(a => a.PatientId)
                .Select(group =>
                {
                    var patient = group.First().Patient;

                    return new DoctorPatientListItemVM
                    {
                        PatientId = patient.Id,
                        Name = patient.User.Name,
                        Phone = patient.User.PhoneNumber,
                        Age = AgeOf(patient.DateOfBirth),
                        Gender = patient.Gender.ToString(),
                        AppointmentsCount = group.Count(),
                        LastVisit = group
                            .Where(a => a.Status == Status.Completed)
                            .Select(a => (DateTime?)AppointmentRules.StartsAt(a))
                            .Max(),
                        NextAppointment = group
                            .Where(a => (a.Status == Status.Pending || a.Status == Status.Confirmed)
                                        && AppointmentRules.StartsAt(a) >= now)
                            .Select(a => (DateTime?)AppointmentRules.StartsAt(a))
                            .Min()
                    };
                })
                .OrderBy(p => p.Name)
                .ToList();

            var totalPages = Math.Max(1, (int)Math.Ceiling(patients.Count / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var model = new DoctorPatientsIndexVM
            {
                Search = term == "" ? null : term,
                Page = page,
                TotalPages = totalPages,
                TotalCount = patients.Count,
                Items = patients.Skip((page - 1) * PageSize).Take(PageSize).ToList()
            };

            return View(model);
        }

        // ------------------------------------------------------------------ Details
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var userId = CurrentUserId;

            var appointments = (await _appointmentRepository.GetAsync(
                a => a.PatientId == id && a.Doctor.UserId == userId,
                include: query => query.Include(a => a.Patient).ThenInclude(p => p.User),
                tracked: false,
                cancellationToken: cancellationToken)).ToList();

           
            if (!appointments.Any(a => a.Status != Status.Cancelled))
                return NotFound();

            var patient = appointments[0].Patient;

            var records = (await _recordRepository.GetAsync(
                r => r.PatientId == id && r.Doctor.UserId == userId,
                include: query => query.Include(r => r.Appointment)
                                       .Include(r => r.Prescriptions)
                                       .Include(r => r.Attachments),
                tracked: false,
                cancellationToken: cancellationToken)).ToList();

            var model = new DoctorPatientDetailsVM
            {
                PatientId = patient.Id,
                Name = patient.User.Name,
                Phone = patient.User.PhoneNumber,
                Age = AgeOf(patient.DateOfBirth),
                Gender = patient.Gender.ToString(),
                BloodType = patient.BloodType,

                Appointments = appointments
                    .OrderByDescending(AppointmentRules.StartsAt)
                    .Select(a => new PatientAppointmentRowVM
                    {
                        Id = a.Id,
                        StartsAt = AppointmentRules.StartsAt(a),
                        Status = a.Status.ToString(),
                        ReasonForVisit = a.ReasonForVisit
                    })
                    .ToList(),

                Records = records
                    .Select(r => new PatientRecordRowVM
                    {
                        Id = r.Id,
                        StartsAt = r.Appointment is null ? null : AppointmentRules.StartsAt(r.Appointment),
                        DiagnosisPreview = Truncate(r.Diagnosis, 80),
                        PrescriptionsCount = r.Prescriptions?.Count ?? 0,
                        AttachmentsCount = r.Attachments?.Count ?? 0
                    })
                    .OrderByDescending(r => r.StartsAt ?? DateTime.MinValue)
                    .ToList()
            };

            return View(model);
        }

        // ------------------------------------------------------------------
        private static string Truncate(string text, int maxLength) =>
            text.Length <= maxLength ? text : text[..maxLength].TrimEnd() + "…";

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
