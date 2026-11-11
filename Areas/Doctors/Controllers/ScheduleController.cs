using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Mvc;
using System.Globalization;
using System.Security.Claims;
using ScheduleDay = Clinic_Management_System.Models.DayOfWeek;

namespace Clinic_Management_System.Areas.Doctors.Controllers
{
    [Area("Doctors")]
    [Authorize(Roles = SD.Doctor_Role)]
    public class ScheduleController : Controller
    {
        private readonly IRepository<DoctorSchedule> _scheduleRepository;
        private readonly IRepository<Doctor> _doctorRepository;
        private readonly IScheduleService _scheduleService;

        public ScheduleController(
            IRepository<DoctorSchedule> scheduleRepository,
            IRepository<Doctor> doctorRepository,
            IScheduleService scheduleService)
        {
            _scheduleRepository = scheduleRepository;
            _doctorRepository = doctorRepository;
            _scheduleService = scheduleService;
        }

        private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

        private Task<Doctor?> GetCurrentDoctorAsync(CancellationToken cancellationToken) =>
            _doctorRepository.GetOneAsync(d => d.UserId == CurrentUserId, tracked: false, cancellationToken: cancellationToken);

        private Task<DoctorSchedule?> GetOwnScheduleAsync(int id, bool tracked, CancellationToken cancellationToken) =>
            _scheduleRepository.GetOneAsync(s => s.Id == id && s.Doctor.UserId == CurrentUserId, tracked: tracked, cancellationToken: cancellationToken);

        public async Task<IActionResult> Index(CancellationToken cancellationToken)
        {
            var schedules = (await _scheduleRepository.GetAsync(
                s => s.Doctor.UserId == CurrentUserId,
                tracked: false,
                cancellationToken: cancellationToken)).ToList();

            var scheduleIndexVM = new ScheduleIndexVM
            {
                Days = Enum.GetValues<ScheduleDay>()
                    .Select(day => new ScheduleDayVM
                    {
                        Day = day.ToString(),
                        Periods = schedules
                            .Where(s => s.Day == day)
                            .OrderBy(s => s.StartTime)
                            .Select(ToPeriod)
                            .ToList()
                    })
                    .ToList()
            };

            return View(scheduleIndexVM);
        }

        [HttpGet]
        public IActionResult Create(ScheduleDay? day)
        {
            return View(new ScheduleFormVM { Day = day });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(ScheduleFormVM model, CancellationToken cancellationToken)
        {
            var doctor = await GetCurrentDoctorAsync(cancellationToken);
            if (doctor is null)
                return Forbid();

            await ValidateScheduleAsync(model, doctor.Id, excludeScheduleId: null, cancellationToken);
            if (!ModelState.IsValid)
                return View(model);

            await _scheduleRepository.AddAsync(new DoctorSchedule
            {
                DoctorId = doctor.Id,
                Day = model.Day!.Value,
                StartTime = model.StartTime!.Value,
                EndTime = model.EndTime!.Value,
                SlotDurationMinutes = model.SlotDurationMinutes
            }, cancellationToken);
            await _scheduleRepository.CommitAsync(cancellationToken);

            TempData["success-notification"] = "Working hours added.";
            return RedirectToAction(nameof(Index));
        }

        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var schedule = await GetOwnScheduleAsync(id, tracked: false, cancellationToken);
            if (schedule is null)
                return NotFound();

            return View(new ScheduleFormVM
            {
                Id = schedule.Id,
                Day = schedule.Day,
                StartTime = schedule.StartTime,
                EndTime = schedule.EndTime,
                SlotDurationMinutes = schedule.SlotDurationMinutes
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(ScheduleFormVM scheduleFormVM, CancellationToken cancellationToken)
        {
            var schedule = await GetOwnScheduleAsync(scheduleFormVM.Id, tracked: true, cancellationToken);
            if (schedule is null)
                return NotFound();

            await ValidateScheduleAsync(scheduleFormVM, schedule.DoctorId, excludeScheduleId: schedule.Id, cancellationToken);

            if (ModelState.IsValid)
            {
                var affected = await _scheduleService.CountUpcomingAffectedAsync(
                    schedule.DoctorId,
                    schedule.Day, schedule.StartTime, schedule.EndTime,
                    scheduleFormVM.Day, scheduleFormVM.StartTime, scheduleFormVM.EndTime,
                    cancellationToken);

                if (affected > 0)
                    ModelState.AddModelError(string.Empty, AffectedMessage(affected));
            }

            if (!ModelState.IsValid)
                return View(scheduleFormVM);

            schedule.Day = scheduleFormVM.Day!.Value;
            schedule.StartTime = scheduleFormVM.StartTime!.Value;
            schedule.EndTime = scheduleFormVM.EndTime!.Value;
            schedule.SlotDurationMinutes = scheduleFormVM.SlotDurationMinutes;
            await _scheduleRepository.CommitAsync(cancellationToken);

            TempData["success-notification"] = "Working hours updated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var schedule = await GetOwnScheduleAsync(id, tracked: true, cancellationToken);
            if (schedule is null)
                return NotFound();

            var affected = await _scheduleService.CountUpcomingAffectedAsync(
                schedule.DoctorId,
                schedule.Day, schedule.StartTime, schedule.EndTime,
                newDay: null, newStart: null, newEnd: null,
                cancellationToken);

            if (affected > 0)
            {
                TempData["error-notification"] = AffectedMessage(affected);
                return RedirectToAction(nameof(Index));
            }

            _scheduleRepository.Delete(schedule);
            await _scheduleRepository.CommitAsync(cancellationToken);

            TempData["success-notification"] = "Working hours deleted.";
            return RedirectToAction(nameof(Index));
        }

        //------------------------------------------------------------------
        private async Task ValidateScheduleAsync(ScheduleFormVM scheduleFormVM, int doctorId, int? excludeScheduleId, CancellationToken cancellationToken)
        {
            if (scheduleFormVM.Day is null || scheduleFormVM.StartTime is null || scheduleFormVM.EndTime is null)
                return;

            var errors = ScheduleRules.ValidateTimes(scheduleFormVM.StartTime!.Value, scheduleFormVM.EndTime!.Value, scheduleFormVM.SlotDurationMinutes);
            foreach (var (field, message) in errors)
                ModelState.AddModelError(field, message);

            if (errors.Count > 0)
                return;

            if (await _scheduleService.HasOverlapAsync(doctorId, scheduleFormVM.Day.Value, scheduleFormVM.StartTime.Value, scheduleFormVM.EndTime.Value, excludeScheduleId, cancellationToken))
                ModelState.AddModelError(nameof(scheduleFormVM.StartTime), "This period overlaps another working period on the same day.");
        }

        private static string AffectedMessage(int count) =>
            $"You have {count} upcoming appointment{(count == 1 ? "" : "s")} in this period. " +
            "Cancel or complete them first, then try again.";

        private static SchedulePeriodVM ToPeriod(DoctorSchedule s)
        {
            var minutes = (int)(s.EndTime.ToTimeSpan() - s.StartTime.ToTimeSpan()).TotalMinutes;

            return new SchedulePeriodVM
            {
                Id = s.Id,
                TimeRange = $"{s.StartTime.ToString("hh:mm tt", CultureInfo.InvariantCulture)} - {s.EndTime.ToString("hh:mm tt", CultureInfo.InvariantCulture)}",
                SlotDurationMinutes = s.SlotDurationMinutes,
                SlotsCount = s.SlotDurationMinutes > 0 ? minutes / s.SlotDurationMinutes : 0
            };
        }
    }
}
