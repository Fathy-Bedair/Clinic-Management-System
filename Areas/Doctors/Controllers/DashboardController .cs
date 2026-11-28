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
        private readonly IClock _clock;

        public DashboardController(
            IRepository<Appointment> appointmentRepository,
            IRepository<DoctorSchedule> scheduleRepository,
            IClock clock)
        {
            _appointmentRepository = appointmentRepository;
            _scheduleRepository = scheduleRepository;
            _clock = clock;
        }

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);

            var now = _clock.ClinicNow;
            var today = DateOnly.FromDateTime(now);

            var daysSinceSaturday = ((int)today.DayOfWeek - (int)DayOfWeek.Saturday + 7) % 7;
            var weekStart = today.AddDays(-daysSinceSaturday);
            var weekEnd = weekStart.AddDays(6);

            var todays = (await _appointmentRepository.GetAsync(
                a => a.Doctor.UserId == userId
                     && a.AppointmentDate == today
                     && a.Status != Status.Cancelled,
                include: query => query.Include(a => a.Patient).ThenInclude(p => p.User)
                                       .Include(a => a.MedicalRecord),
                orderBy: q => q.OrderBy(a => a.AppointmentTime),
                tracked: false,
                cancellationToken: cancellationToken)).ToList();

            var next = todays.FirstOrDefault(a =>
                (a.Status == Status.Pending || a.Status == Status.Confirmed)
                && AppointmentRules.StartsAt(a) >= now);

            if (next is null)
            {
                next = await _appointmentRepository.GetOneAsync(
                    a => a.Doctor.UserId == userId
                         && a.AppointmentDate > today
                         && (a.Status == Status.Pending || a.Status == Status.Confirmed),
                    include: query => query.Include(a => a.Patient).ThenInclude(p => p.User)
                                           .Include(a => a.MedicalRecord),
                    orderBy: q => q.OrderBy(a => a.AppointmentDate).ThenBy(a => a.AppointmentTime),
                    tracked: false,
                    cancellationToken: cancellationToken);
            }

            var weekCount = await _appointmentRepository.CountAsync(
                a => a.Doctor.UserId == userId
                     && a.Status != Status.Cancelled
                     && a.AppointmentDate >= weekStart
                     && a.AppointmentDate <= weekEnd,
                cancellationToken: cancellationToken);

            var totalPatients = await _appointmentRepository.CountDistinctAsync(
                a => a.Doctor.UserId == userId && a.Status != Status.Cancelled,
                a => a.PatientId,
                cancellationToken);

            var hasWorkingHours = await _scheduleRepository.AnyAsync(
                s => s.Doctor.UserId == userId,
                cancellationToken: cancellationToken);

            var model = new DoctorDashboardVM
            {
                TodayCount = todays.Count,
                WeekCount = weekCount,
                WeekLabel = $"{weekStart.ToString("dd MMM", CultureInfo.InvariantCulture)} - {weekEnd.ToString("dd MMM", CultureInfo.InvariantCulture)}",

                TotalPatients = totalPatients,

                HasWorkingHours = hasWorkingHours,
                NextAppointment = next is null ? null : ToItem(next),
                TodayAppointments = todays.Select(ToItem).ToList()
            };

            return View(model);
        }

        private DoctorAppointmentVM ToItem(Appointment a) => new()
        {
            Id = a.Id,
            StartsAt = AppointmentRules.StartsAt(a),
            PatientName = a.Patient.User.Name,
            ReasonForVisit = a.ReasonForVisit,
            Status = a.Status.ToString(),
            CanConfirm = DoctorAppointmentRules.CanConfirm(a, _clock.ClinicNow),
            CanWriteRecord = DoctorAppointmentRules.CanWriteRecord(a, _clock.ClinicNow)
        };
    }
}