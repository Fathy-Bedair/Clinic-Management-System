namespace Clinic_Management_System.Services
{
    
    public static class AppointmentRules
    { 
        public const int MaxDaysAhead = 30;            
        public const int CancellationWindowHours = 24;

        public static DateTime StartsAt(Appointment a) => a.AppointmentDate.ToDateTime(a.AppointmentTime);

        public static bool IsBookableDate(DateOnly date)
        {
            var today = DateOnly.FromDateTime(DateTime.Now);
            return date >= today && date <= today.AddDays(MaxDaysAhead);
        }

        public static bool CanCancel(Appointment a) =>
            (a.Status == Status.Pending || a.Status == Status.Confirmed)
            && StartsAt(a) - DateTime.Now > TimeSpan.FromHours(CancellationWindowHours);
    }

    public interface IAppointmentService
    {
        Task<IReadOnlyList<TimeOnly>> GetAvailableSlotsAsync(int doctorId, DateOnly date, CancellationToken cancellationToken);
    }

    public class AppointmentService : IAppointmentService
    {
        private readonly IRepository<DoctorSchedule> _scheduleRepository;
        private readonly IRepository<Appointment> _appointmentRepository;

        public AppointmentService(IRepository<DoctorSchedule> scheduleRepository, IRepository<Appointment> appointmentRepository)
        {
            _scheduleRepository = scheduleRepository;
            _appointmentRepository = appointmentRepository;
        }

        public async Task<IReadOnlyList<TimeOnly>> GetAvailableSlotsAsync(int doctorId, DateOnly date, CancellationToken cancellationToken)
        {

            var day = Enum.Parse<Clinic_Management_System.Models.DayOfWeek>(date.DayOfWeek.ToString());

            var schedules = (await _scheduleRepository.GetAsync(s => s.DoctorId == doctorId && s.Day == day, tracked: false, cancellationToken: cancellationToken)).ToList();

            if (schedules.Count == 0)
                return Array.Empty<TimeOnly>();

            var taken = (await _appointmentRepository.GetAsync(
                a => a.DoctorId == doctorId && a.AppointmentDate == date && a.Status != Status.Cancelled,
                tracked: false,
                cancellationToken: cancellationToken))
                .Select(a => a.AppointmentTime)
                .ToHashSet();

            var now = DateTime.Now;
            var isToday = date == DateOnly.FromDateTime(now);
            var nowTime = TimeOnly.FromDateTime(now);

            var slots = new List<TimeOnly>();
            foreach (var schedule in schedules)
            {
                if (schedule.SlotDurationMinutes <= 0)
                    continue;

                var step = TimeSpan.FromMinutes(schedule.SlotDurationMinutes);
                var cursor = schedule.StartTime.ToTimeSpan();
                var end = schedule.EndTime.ToTimeSpan();

                while (cursor + step <= end)
                {
                    var slot = TimeOnly.FromTimeSpan(cursor);
                    if (!taken.Contains(slot) && (!isToday || slot > nowTime))
                        slots.Add(slot);

                    cursor += step;
                }
            }

            return slots.Distinct().OrderBy(t => t).ToList();
        }
    }
}