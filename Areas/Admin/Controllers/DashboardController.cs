using Microsoft.AspNetCore.Mvc;
using System.Globalization;

namespace Clinic_Management_System.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = $"{SD.Super_Admin_Role},{SD.Admin_Role}")]
    public class DashboardController : Controller
    {
        private readonly ApplicationDbContext _context;
        private readonly IClock _clock;

        public DashboardController(ApplicationDbContext context, IClock clock)
        {
            _context = context;
            _clock = clock;
        }

        // ------------------------------------------------------------------ Index
        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var today = _clock.ClinicToday;
            var monthStart = new DateOnly(today.Year, today.Month, 1);
            var nextMonthStart = monthStart.AddMonths(1);

            var model = new AdminDashboardVM
            {
                ActiveDoctors = await _context.Doctors.CountAsync(d => d.User.IsActive, cancellationToken),
                ActivePatients = await _context.Patients.CountAsync(p => p.User.IsActive, cancellationToken),

                TodayAppointments = await _context.Appointments.CountAsync(
                    a => a.AppointmentDate == today && a.Status != Status.Cancelled, cancellationToken),

                PendingAppointments = await _context.Appointments.CountAsync(
                    a => a.Status == Status.Pending && a.AppointmentDate >= today, cancellationToken),

                RevenueThisMonth = await _context.Appointments
                    .Where(a => a.Status == Status.Completed && a.AppointmentDate >= monthStart && a.AppointmentDate < nextMonthStart)
                    .SumAsync(a => a.Fee, cancellationToken)
            };

            return View(model);
        }

        // ------------------------------------------------------------------ GetChartData
        [HttpGet]
        public async Task<IActionResult> GetChartData(CancellationToken cancellationToken)
        {
            var today = _clock.ClinicToday;

            var firstDay = today.AddDays(-29);

            var perDay = (await _context.Appointments.AsNoTracking()
                    .Where(a => a.AppointmentDate >= firstDay && a.AppointmentDate <= today && a.Status != Status.Cancelled)
                    .GroupBy(a => a.AppointmentDate)
                    .Select(g => new { Date = g.Key, Count = g.Count() })
                    .ToListAsync(cancellationToken))
                .ToDictionary(x => x.Date, x => x.Count);

            var days = Enumerable.Range(0, 30).Select(i => firstDay.AddDays(i)).ToList();

            var topSpecializations = await _context.Appointments.AsNoTracking()
                .Where(a => a.Status != Status.Cancelled)
                .GroupBy(a => a.Doctor.Specialization.Name)
                .Select(g => new { Name = g.Key, Count = g.Count() })
                .OrderByDescending(x => x.Count)
                .ThenBy(x => x.Name)
                .Take(6)
                .ToListAsync(cancellationToken);

            var monthStart = new DateOnly(today.Year, today.Month, 1);
            var firstMonth = monthStart.AddMonths(-5);

            var perMonth = (await _context.Appointments.AsNoTracking()
                    .Where(a => a.Status == Status.Completed && a.AppointmentDate >= firstMonth && a.AppointmentDate < monthStart.AddMonths(1))
                    .GroupBy(a => new { a.AppointmentDate.Year, a.AppointmentDate.Month })
                    .Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(a => a.Fee) })
                    .ToListAsync(cancellationToken))
                .ToDictionary(x => (x.Year, x.Month), x => x.Total);

            var months = Enumerable.Range(0, 6).Select(i => firstMonth.AddMonths(i)).ToList();

            return Json(new
            {
                appointments = new
                {
                    labels = days.Select(d => d.ToString("dd MMM", CultureInfo.InvariantCulture)),
                    values = days.Select(d => perDay.GetValueOrDefault(d))
                },
                specializations = new
                {
                    labels = topSpecializations.Select(x => x.Name),
                    values = topSpecializations.Select(x => x.Count)
                },
                revenue = new
                {
                    labels = months.Select(m => m.ToString("MMM yyyy", CultureInfo.InvariantCulture)),
                    values = months.Select(m => perMonth.GetValueOrDefault((m.Year, m.Month)))
                }
            });
        }
    }
}