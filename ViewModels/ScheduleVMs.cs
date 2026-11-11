namespace Clinic_Management_System.ViewModels
{
    public class ScheduleIndexVM
    {
        public List<ScheduleDayVM> Days { get; set; } = new();
        public bool HasAnyPeriod => Days.Any(d => d.Periods.Count > 0);
    }

    public class ScheduleDayVM
    {
        public string Day { get; set; } = string.Empty;
        public List<SchedulePeriodVM> Periods { get; set; } = new();
    }

    public class SchedulePeriodVM
    {
        public int Id { get; set; }
        public string TimeRange { get; set; } = string.Empty;
        public int SlotDurationMinutes { get; set; }
        public int SlotsCount { get; set; }
    }

    public class ScheduleFormVM
    {
        public int Id { get; set; }  

        [Required(ErrorMessage = "Please choose a day.")]
        public Models.DayOfWeek? Day { get; set; }

        [Required(ErrorMessage = "Please choose a start time.")]
        [Display(Name = "Start time")]
        public TimeOnly? StartTime { get; set; }

        [Required(ErrorMessage = "Please choose an end time.")]
        [Display(Name = "End time")]
        public TimeOnly? EndTime { get; set; }

        [Range(5, 240, ErrorMessage = "The slot length must be between 5 and 240 minutes.")]
        [Display(Name = "Slot length (minutes)")]
        public int SlotDurationMinutes { get; set; } = 15;
    }
}