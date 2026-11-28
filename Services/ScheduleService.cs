namespace Clinic_Management_System.Services
{
    public static class ScheduleRules
    {
        public static List<(string Field, string Message)> ValidateTimes(TimeOnly start, TimeOnly end, int slotMinutes)
        {
            var errors = new List<(string Field, string Message)>();

            if (end <= start)
            {
                errors.Add(("EndTime", "End time must be after the start time."));
                return errors;
            }

            if (slotMinutes <= 0)
                return errors;

            var minutes = (int)(end.ToTimeSpan() - start.ToTimeSpan()).TotalMinutes;
            if (slotMinutes > minutes || minutes % slotMinutes != 0)
                errors.Add(("SlotDurationMinutes", $"This period is {minutes} minutes, which does not divide evenly into {slotMinutes}-minute slots."));

            return errors;
        }
    }

    public interface IScheduleService
    {
        /// <summary>True if the doctor already has a period on that day that overlaps [start, end).</summary>
        Task<bool> HasOverlapAsync(int doctorId, DayOfWeek day, TimeOnly start, TimeOnly end, int? excludeScheduleId, CancellationToken cancellationToken = default);

        /// <summary>
        /// How many UPCOMING active appointments (Pending / Confirmed) sit in the old period and would no longer be
        /// covered after the change. Pass null new values to ask "what if this period is deleted?".
        /// </summary>
        Task<int> CountUpcomingAffectedAsync(
            int doctorId,
            DayOfWeek oldDay, TimeOnly oldStart, TimeOnly oldEnd,
            DayOfWeek? newDay, TimeOnly? newStart, TimeOnly? newEnd,
            CancellationToken cancellationToken = default);
    }

    public class ScheduleService : IScheduleService
    {
        private readonly IRepository<DoctorSchedule> _scheduleRepository;
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IClock _clock;

        public ScheduleService(IRepository<DoctorSchedule> scheduleRepository, IRepository<Appointment> appointmentRepository, IClock clock)
        {
            _scheduleRepository = scheduleRepository;
            _appointmentRepository = appointmentRepository;
            _clock = clock;
        }

        public Task<bool> HasOverlapAsync(int doctorId, DayOfWeek day, TimeOnly start, TimeOnly end, int? excludeScheduleId, CancellationToken cancellationToken = default)
        {
            return  _scheduleRepository.AnyAsync(
                s => s.DoctorId == doctorId
                     && s.Day == day
                     && (excludeScheduleId == null || s.Id != excludeScheduleId)
                     && start < s.EndTime
                     && end > s.StartTime,
                cancellationToken);
        }

        public Task<int> CountUpcomingAffectedAsync(
            int doctorId,
            DayOfWeek oldDay, TimeOnly oldStart, TimeOnly oldEnd,
            DayOfWeek? newDay, TimeOnly? newStart, TimeOnly? newEnd,
            CancellationToken cancellationToken = default)
        {
            var isSameDayEdit = newDay == oldDay && newStart.HasValue && newEnd.HasValue;

            if (isSameDayEdit && newStart!.Value <= oldStart && newEnd!.Value >= oldEnd)
                return Task.FromResult(0);

            var now = _clock.ClinicNow;
            var today = DateOnly.FromDateTime(now);
            var nowTime = TimeOnly.FromDateTime(now);

            var newStartVal = newStart.GetValueOrDefault();
            var newEndVal = newEnd.GetValueOrDefault();

            var anchorSunday = new DateOnly(2000, 1, 2);
            var targetDay = (int)oldDay;

            return _appointmentRepository.CountAsync(
                a => a.DoctorId == doctorId
                     && (a.Status == Status.Pending || a.Status == Status.Confirmed)
                     && (a.AppointmentDate > today || (a.AppointmentDate == today && a.AppointmentTime > nowTime))
                     && a.AppointmentTime >= oldStart
                     && a.AppointmentTime < oldEnd
                     && (!isSameDayEdit || a.AppointmentTime < newStartVal || a.AppointmentTime >= newEndVal)
                     && EF.Functions.DateDiffDay(anchorSunday, a.AppointmentDate) % 7 == targetDay,
                cancellationToken);

        }
    }
}
