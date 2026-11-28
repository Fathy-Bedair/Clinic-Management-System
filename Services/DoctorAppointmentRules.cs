namespace Clinic_Management_System.Services
{
    public static class DoctorAppointmentRules
    {
        public static readonly TimeSpan WriteRecordWindow = TimeSpan.FromHours(10);
        public static readonly TimeSpan EditRecordWindow = TimeSpan.FromHours(24);

        public static bool CanConfirm(Appointment a, DateTime now) =>
            CanConfirm(a.Status, AppointmentRules.StartsAt(a), now);

        public static bool CanConfirm(Status status, DateTime startsAt, DateTime now) =>
            status == Status.Pending && startsAt > now;

        public static bool CanCancel(Appointment a, DateTime now) =>
            (a.Status == Status.Pending || a.Status == Status.Confirmed)
            && AppointmentRules.StartsAt(a) > now;

        public static bool CanMarkNoShow(Appointment a, DateTime now) =>
            a.Status == Status.Confirmed && AppointmentRules.StartsAt(a) <= now;

        /// <summary>Needs a.MedicalRecord to be loaded (Include) - otherwise it looks like "no record yet".</summary>
        public static bool CanWriteRecord(Appointment a, DateTime now) =>
            CanWriteRecord(a.Status, AppointmentRules.StartsAt(a), a.MedicalRecord is not null, now);

        public static bool CanWriteRecord(Status status, DateTime startsAt, bool hasMedicalRecord, DateTime now) =>
            status == Status.Confirmed
            && startsAt <= now
            && now <= startsAt.Add(WriteRecordWindow)
            && !hasMedicalRecord;

        public static bool CanEditRecord(MedicalRecord record, DateTime now) =>
            record.CreatedAt != default
            && now <= record.CreatedAt.Add(EditRecordWindow);
    }
}