using ScheduleDay = Clinic_Management_System.Models.DayOfWeek; 

namespace Clinic_Management_System.Services
{
    public static class ScheduleRules
    {
        public static ScheduleDay ToScheduleDay(DateOnly date) =>
            Enum.Parse<ScheduleDay>(date.DayOfWeek.ToString());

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
        Task<bool> HasOverlapAsync(int doctorId, ScheduleDay day, TimeOnly start, TimeOnly end, int? excludeScheduleId, CancellationToken cancellationToken = default);

        /// <summary>
        /// How many UPCOMING active appointments (Pending / Confirmed) sit in the old period and would no longer be
        /// covered after the change. Pass null new values to ask "what if this period is deleted?".
        /// </summary>
        Task<int> CountUpcomingAffectedAsync(
            int doctorId,
            ScheduleDay oldDay, TimeOnly oldStart, TimeOnly oldEnd,
            ScheduleDay? newDay, TimeOnly? newStart, TimeOnly? newEnd,
            CancellationToken cancellationToken = default);
    }

    public class ScheduleService : IScheduleService
    {
        private readonly IRepository<DoctorSchedule> _scheduleRepository;
        private readonly IRepository<Appointment> _appointmentRepository;

        public ScheduleService(IRepository<DoctorSchedule> scheduleRepository, IRepository<Appointment> appointmentRepository)
        {
            _scheduleRepository = scheduleRepository;
            _appointmentRepository = appointmentRepository;
        }

        public async Task<bool> HasOverlapAsync(int doctorId, ScheduleDay day, TimeOnly start, TimeOnly end, int? excludeScheduleId, CancellationToken cancellationToken = default)
        {
            var sameDay = await _scheduleRepository.GetAsync(
                s => s.DoctorId == doctorId && s.Day == day && (excludeScheduleId == null || s.Id != excludeScheduleId),
                tracked: false,
                cancellationToken: cancellationToken);

            return sameDay.Any(s => start < s.EndTime && end > s.StartTime);
        }

        public async Task<int> CountUpcomingAffectedAsync(
            int doctorId,
            ScheduleDay oldDay, TimeOnly oldStart, TimeOnly oldEnd,
            ScheduleDay? newDay, TimeOnly? newStart, TimeOnly? newEnd,
            CancellationToken cancellationToken = default)
        {
            var now = DateTime.Now;
            var today = DateOnly.FromDateTime(now);
            var nowTime = TimeOnly.FromDateTime(now);

            var upcoming = await _appointmentRepository.GetAsync(
                a => a.DoctorId == doctorId
                     && a.AppointmentDate >= today
                     && (a.Status == Status.Pending || a.Status == Status.Confirmed),
                tracked: false,
                cancellationToken: cancellationToken);

            return upcoming.Count(a =>
            {
                if (a.AppointmentDate == today && a.AppointmentTime <= nowTime)
                    return false;                                                    // already in the past

                if (ScheduleRules.ToScheduleDay(a.AppointmentDate) != oldDay)
                    return false;                                                    // another weekday

                if (a.AppointmentTime < oldStart || a.AppointmentTime >= oldEnd)
                    return false;                                                    // not inside the period being changed

                var stillCovered = newDay == oldDay
                                   && newStart.HasValue && newEnd.HasValue
                                   && a.AppointmentTime >= newStart.Value && a.AppointmentTime < newEnd.Value;

                return !stillCovered;
            });
        }
    }
}
