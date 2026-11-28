namespace Clinic_Management_System.Services
{
    public static class DoctorAppointmentRules
    {
        public static bool CanConfirm(Appointment a, DateTime now) =>
        a.Status == Status.Pending && AppointmentRules.StartsAt(a) > now;

        public static bool CanCancel(Appointment a, DateTime now) =>
            (a.Status == Status.Pending || a.Status == Status.Confirmed)
            && AppointmentRules.StartsAt(a) > now;

        public static bool CanMarkNoShow(Appointment a, DateTime now) =>
            a.Status == Status.Confirmed && AppointmentRules.StartsAt(a) <= now;

        /// <summary>Needs a.MedicalRecord to be loaded (Include) - otherwise it looks like "no record yet".</summary>
        public static bool CanWriteRecord(Appointment a, DateTime now) =>
            a.Status == Status.Confirmed && AppointmentRules.StartsAt(a) <= now && a.MedicalRecord is null;
    }
}