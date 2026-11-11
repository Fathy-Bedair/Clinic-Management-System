namespace Clinic_Management_System.Services
{
    public static class DoctorAppointmentRules
    {
        public static bool CanConfirm(Appointment a) =>
            a.Status == Status.Pending && AppointmentRules.StartsAt(a) > DateTime.Now;

        public static bool CanCancel(Appointment a) =>
            (a.Status == Status.Pending || a.Status == Status.Confirmed) && AppointmentRules.StartsAt(a) > DateTime.Now;

        public static bool CanMarkNoShow(Appointment a) =>
            a.Status == Status.Confirmed && AppointmentRules.StartsAt(a) <= DateTime.Now;

        /// <summary>Needs a.MedicalRecord to be loaded (Include) - otherwise it looks like "no record yet".</summary>
        public static bool CanWriteRecord(Appointment a) =>
            a.Status == Status.Confirmed && AppointmentRules.StartsAt(a) <= DateTime.Now && a.MedicalRecord is null;
    }
}