using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using System.Security.Claims;

namespace Clinic_Management_System.Areas.Patients.Controllers
{
    [Area("Patients")]
    [Authorize(Roles = SD.Patient_Role)]
    public class MedicalRecordsController : Controller
    {
        // Medical files live OUTSIDE wwwroot, so nobody can open them with a direct URL.
        // They can only be reached through Download(), which checks that the file belongs to the signed-in patient.
        // CONVENTION: Attachment.FilePath = file name relative to this folder. The future Doctor upload must save here.
        private const string StorageFolder = "App_Data/MedicalFiles";
        private const int PageSize = 10;

        private readonly IRepository<MedicalRecord> _recordRepository;
        private readonly IRepository<Attachment> _attachmentRepository;
        private readonly IWebHostEnvironment _environment;

        public MedicalRecordsController(
            IRepository<MedicalRecord> recordRepository,
            IRepository<Attachment> attachmentRepository,
            IWebHostEnvironment environment)
        {
            _recordRepository = recordRepository;
            _attachmentRepository = attachmentRepository;
            _environment = environment;
        }


        private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

        public async Task<IActionResult> Index(int page = 1, CancellationToken cancellationToken = default)
        {
            var userId = CurrentUserId;


            var baseQuery = _recordRepository.Query()
                .Where(r => r.Patient.UserId == userId);

            var totalCount = await baseQuery.CountAsync(cancellationToken);
            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var rows = totalCount == 0
                ? new()
                : await baseQuery
                    .OrderByDescending(r => r.Appointment != null ? (DateOnly?)r.Appointment.AppointmentDate : null)
                    .ThenByDescending(r => r.Appointment != null ? (TimeOnly?)r.Appointment.AppointmentTime : null)
                    .ThenByDescending(r => r.Id)
                    .Skip((page - 1) * PageSize)
                    .Take(PageSize)
                    .Select(r => new
                    {
                        r.Id,
                        r.AppointmentId,
                        AppointmentDate = r.Appointment != null ? (DateOnly?)r.Appointment.AppointmentDate : null,
                        AppointmentTime = r.Appointment != null ? (TimeOnly?)r.Appointment.AppointmentTime : null,
                        DoctorName = r.Doctor.User.Name,
                        SpecializationName = r.Doctor.Specialization.Name,
                        r.Diagnosis,
                        PrescriptionsCount = r.Prescriptions!.Count(),
                        AttachmentsCount = r.Attachments!.Count()
                    })
                    .ToListAsync(cancellationToken);

            var items = rows.Select(r => new MedicalRecordListItemVM
            {
                Id = r.Id,
                AppointmentId = r.AppointmentId,
                StartsAt = r.AppointmentDate.HasValue && r.AppointmentTime.HasValue
            ? r.AppointmentDate.Value.ToDateTime(r.AppointmentTime.Value)
            : null,
                DoctorName = r.DoctorName,
                SpecializationName = r.SpecializationName,
                DiagnosisPreview = Truncate(r.Diagnosis, 80),
                PrescriptionsCount = r.PrescriptionsCount,
                AttachmentsCount = r.AttachmentsCount
            }).ToList();

            var model = new MedicalRecordsIndexVM
            {
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                Items = items
            };

            return View(model);
        }

        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            
            var record = await _recordRepository.GetOneAsync(
                r => r.Id == id && r.Patient.UserId == CurrentUserId,
                include: q => q.Include(r => r.Appointment)
                               .Include(r => r.Doctor).ThenInclude(d => d.User)
                               .Include(r => r.Doctor).ThenInclude(d => d.Specialization)
                               .Include(r => r.Prescriptions)
                               .Include(r => r.Attachments),
                tracked: false,
                cancellationToken: cancellationToken);

            if (record is null)
                return NotFound();

            var medicalRecordDetailsVM = new MedicalRecordDetailsVM
            {
                Id = record.Id,
                AppointmentId = record.AppointmentId,
                StartsAt = record.Appointment is null ? null : AppointmentRules.StartsAt(record.Appointment),
                DoctorName = record.Doctor.User.Name,
                SpecializationName = record.Doctor.Specialization.Name,
                Diagnosis = record.Diagnosis,
                Symptoms = record.Symptoms,
                Notes = record.Notes,
                Prescriptions = (record.Prescriptions ?? new List<Prescription>())
                    .Select(p => new PrescriptionItemVM
                    {
                        MedicineName = p.MedicineName,
                        Dosage = p.Dosage,
                        Frequency = p.Frequency,
                        DurationDays = p.DurationDays
                    })
                    .ToList(),
                Attachments = (record.Attachments ?? new List<Attachment>())
                    .Select(a => new AttachmentItemVM { Id = a.Id, FileName = a.FileName })
                    .ToList()
            };

            return View(medicalRecordDetailsVM);
        }

        public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
        {
            var attachment = await _attachmentRepository.GetOneAsync(
                a => a.Id == id && a.MedicalRecord.Patient.UserId == CurrentUserId,
                tracked: false,
                cancellationToken: cancellationToken);

            if (attachment is null)
                return NotFound();

            var root = Path.GetFullPath(Path.Combine(_environment.ContentRootPath, StorageFolder));
            var fullPath = Path.GetFullPath(Path.Combine(root, attachment.FilePath));

            if (!fullPath.StartsWith(root + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || !System.IO.File.Exists(fullPath))
            {
                return NotFound();
            }

            // Derive the content type from the file name instead of trusting the stored FileType
            if (!new FileExtensionContentTypeProvider().TryGetContentType(attachment.FileName, out var contentType))
                contentType = "application/octet-stream";

            Response.Headers["X-Content-Type-Options"] = "nosniff";

            // fileDownloadName => Content-Disposition: attachment (the browser downloads it, never renders it)
            return PhysicalFile(fullPath, contentType, attachment.FileName);
        }

        private static MedicalRecordListItemVM ToListItem(MedicalRecord r) => new()
        {
            Id = r.Id,
            AppointmentId = r.AppointmentId,
            StartsAt = r.Appointment is null ? null : AppointmentRules.StartsAt(r.Appointment),
            DoctorName = r.Doctor.User.Name,
            SpecializationName = r.Doctor.Specialization.Name,
            DiagnosisPreview = Truncate(r.Diagnosis, 80),
            PrescriptionsCount = r.Prescriptions?.Count ?? 0,
            AttachmentsCount = r.Attachments?.Count ?? 0
        };

        private static string Truncate(string text, int maxLength) =>
            text.Length <= maxLength ? text : text[..maxLength].TrimEnd() + "…";
    }
}

