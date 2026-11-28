using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;
using Clinic_Management_System.Services;

namespace Clinic_Management_System.Areas.Patients.Controllers
{
    [Area("Patients")]
    [Authorize(Roles = SD.Patient_Role)]
    public class DashboardController : Controller
    {
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<MedicalRecord> _medicalRecordRepository;
        private readonly IClock _clock;

        public DashboardController(IRepository<Appointment> appointmentRepository, IRepository<MedicalRecord> medicalRecordRepository, IClock clock)
        {
            _appointmentRepository = appointmentRepository;
            _medicalRecordRepository = medicalRecordRepository;
            _clock = clock;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var appointments = (await _appointmentRepository.GetAsync(a => a.Patient.UserId == userId,
                include: q => q.Include(a => a.Doctor).ThenInclude(d => d.User)
                               .Include(a => a.Doctor).ThenInclude(d => d.Specialization),
                tracked: false,cancellationToken: cancellationToken)).ToList();

            var upcoming = appointments
                .Where(a => (a.Status == Status.Pending || a.Status == Status.Confirmed) && AppointmentRules.StartsAt(a) >= _clock.ClinicNow).OrderBy(AppointmentRules.StartsAt).ToList();

            var completed = appointments.Where(a => a.Status == Status.Completed).ToList();

            var lastVisit = completed.OrderByDescending(AppointmentRules.StartsAt).FirstOrDefault();

            var withPrescriptions = await _medicalRecordRepository.GetAsync(
                r => r.Patient.UserId == userId && r.Prescriptions.Any(),
                tracked: false, cancellationToken: cancellationToken);

            var patientDashboardVM = new PatientDashboardVM
            {
                UpcomingCount = upcoming.Count,
                CompletedVisitsCount = completed.Count,
                PrescriptionsCount = withPrescriptions.Count(),
                UpcomingAppointments = upcoming.Take(3).Select(ToItem).ToList(),
                LastVisit = lastVisit is null ? null : ToItem(lastVisit)
            };

            return View(patientDashboardVM);
        }
        private static DashboardAppointmentVM ToItem(Appointment a) => new()
        {
            Id = a.Id,
            StartsAt = AppointmentRules.StartsAt(a),
            DoctorName = a.Doctor.User.Name,
            SpecializationName = a.Doctor.Specialization.Name,
            Status = a.Status.ToString()
        };
    }
}
