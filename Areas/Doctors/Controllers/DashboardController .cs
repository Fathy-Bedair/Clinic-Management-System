using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using System.Security.Claims;

namespace Clinic_Management_System.Areas.Doctors.Controllers
{
    [Area("Doctors")]
    [Authorize(Roles = SD.Doctor_Role)]
    public class DashboardController : Controller
    {
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<DoctorSchedule> _scheduleRepository;

        public DashboardController(
            IRepository<Appointment> appointmentRepository,
            IRepository<DoctorSchedule> scheduleRepository)
        {
            _appointmentRepository = appointmentRepository;
            _scheduleRepository = scheduleRepository;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);

            var daysSinceSaturday = ((int)today.DayOfWeek - (int)System.DayOfWeek.Saturday + 7) % 7;
            var weekStart = today.AddDays(-daysSinceSaturday);
            var weekEnd = weekStart.AddDays(6);

            var allActive = (await _appointmentRepository.GetAsync(
                a => a.Doctor.UserId == userId && a.Status != Status.Cancelled,
                tracked: false,
                cancellationToken: cancellationToken)).ToList();

            var fromToday = (await _appointmentRepository.GetAsync(
                a => a.Doctor.UserId == userId && a.AppointmentDate >= today && a.Status != Status.Cancelled,
                include: query => query.Include(a => a.Patient).ThenInclude(p => p.User)
                                       .Include(a => a.MedicalRecord),
                tracked: false,
                cancellationToken: cancellationToken)).ToList();

            var todays = fromToday
                .Where(a => a.AppointmentDate == today)
                .OrderBy(a => a.AppointmentTime)
                .ToList();

            var next = fromToday
                .Where(a => (a.Status == Status.Pending || a.Status == Status.Confirmed)
                            && AppointmentRules.StartsAt(a) >= now)
                .OrderBy(AppointmentRules.StartsAt)
                .FirstOrDefault();

            var hasWorkingHours = (await _scheduleRepository.GetAsync(
                s => s.Doctor.UserId == userId,
                tracked: false,
                cancellationToken: cancellationToken)).Any();

            var model = new DoctorDashboardVM
            {
                TodayCount = todays.Count,
                WeekCount = allActive.Count(a => a.AppointmentDate >= weekStart && a.AppointmentDate <= weekEnd),
                WeekLabel = $"{weekStart.ToString("dd MMM", CultureInfo.InvariantCulture)} - {weekEnd.ToString("dd MMM", CultureInfo.InvariantCulture)}",

                TotalPatients = allActive.Select(a => a.PatientId).Distinct().Count(),

                HasWorkingHours = hasWorkingHours,
                NextAppointment = next is null ? null : ToItem(next),
                TodayAppointments = todays.Select(ToItem).ToList()
            };

            return View(model);
        }

        private static DoctorAppointmentVM ToItem(Appointment a) => new()
        {
            Id = a.Id,
            StartsAt = AppointmentRules.StartsAt(a),
            PatientName = a.Patient.User.Name,
            ReasonForVisit = a.ReasonForVisit,
            Status = a.Status.ToString(),
            CanConfirm = DoctorAppointmentRules.CanConfirm(a),
            CanWriteRecord = DoctorAppointmentRules.CanWriteRecord(a)
        };
    }
}