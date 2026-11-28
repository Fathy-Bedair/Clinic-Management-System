namespace Clinic_Management_System.Utilities
{
    public interface IClock
    {
        DateTime UtcNow { get; }
        DateTime ClinicNow { get; }
        DateOnly ClinicToday { get; }
    }

    public class ClinicClock : IClock
    {
        private static readonly TimeZoneInfo ClinicTimeZone =
            TimeZoneInfo.FindSystemTimeZoneById("Africa/Cairo");

        public DateTime UtcNow => DateTime.UtcNow;

        public DateTime ClinicNow =>
            TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, ClinicTimeZone);

        public DateOnly ClinicToday => DateOnly.FromDateTime(ClinicNow);
    }
}
