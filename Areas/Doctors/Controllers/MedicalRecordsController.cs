using Clinic_Management_System.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.StaticFiles;
using System.Security.Claims;

namespace Clinic_Management_System.Areas.Doctors.Controllers
{
    [Area("Doctors")]
    [Authorize(Roles = SD.Doctor_Role)]
    public class MedicalRecordsController : Controller
    {
        private readonly IRepository<MedicalRecord> _recordRepository;
        private readonly IRepository<Appointment> _appointmentRepository;
        private readonly IRepository<Attachment> _attachmentRepository;
        private readonly IMedicalFileStorage _storage;
        private readonly IClock _clock;

        public MedicalRecordsController(
            IRepository<MedicalRecord> recordRepository,
            IRepository<Appointment> appointmentRepository,
            IRepository<Attachment> attachmentRepository,
            IMedicalFileStorage storage,
            IClock clock)
        {
            _recordRepository = recordRepository;
            _appointmentRepository = appointmentRepository;
            _attachmentRepository = attachmentRepository;
            _storage = storage;
            _clock = clock;
        }

        private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);
        // ------------------------------------------------------------------ Create
        // GET /Doctors/MedicalRecords/Create?appointmentId=5
        [HttpGet]
        public async Task<IActionResult> Create(int appointmentId, CancellationToken cancellationToken)
        {
            var appointment = await GetOwnAppointmentAsync(appointmentId, tracked: false, cancellationToken);
            if (appointment is null)
                return NotFound();

            var blocked = CheckCanWrite(appointment);
            if (blocked is not null)
                return blocked;

            var model = new MedicalRecordFormVM { AppointmentId = appointment.Id };
            FillDisplay(model, appointment);
            return View(model);
        }

        // 30 MB: up to 5 files of 5 MB plus the form fields. Anything bigger is rejected before it is read.
        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(30_000_000)]
        public async Task<IActionResult> Create(MedicalRecordFormVM model, CancellationToken cancellationToken)
        {
            var appointment = await GetOwnAppointmentAsync(model.AppointmentId, tracked: true, cancellationToken);
            if (appointment is null)
                return NotFound();

            var blocked = CheckCanWrite(appointment);
            if (blocked is not null)
                return blocked;

            FillDisplay(model, appointment);

            var uploads = GetUploads(model);
            await ValidateUploadsAsync(model, uploads, alreadyKept: 0, cancellationToken);
            if (!ModelState.IsValid)
                return View(model);

            var saved = new List<StoredFile>();
            try
            {
                foreach (var file in uploads)
                    saved.Add(await _storage.SaveAsync(file, cancellationToken));

                var record = new MedicalRecord
                {
                    AppointmentId = appointment.Id,
                    PatientId = appointment.PatientId, 
                    DoctorId = appointment.DoctorId,
                    CreatedAt = _clock.ClinicNow,
                    Diagnosis = model.Diagnosis.Trim(),
                    Symptoms = Clean(model.Symptoms),
                    Notes = Clean(model.Notes),
                    Prescriptions = model.Prescriptions.Select(ToPrescription).ToList(),
                    Attachments = saved.Select(ToAttachment).ToList()
                };

                await _recordRepository.AddAsync(record, cancellationToken);
                appointment.Status = Status.Completed;

                // ONE SaveChanges = one transaction: the record, its prescriptions, its attachments AND the new
                // appointment status are saved together or not at all (never a record with a still-Confirmed visit).
                await _recordRepository.CommitAsync(cancellationToken);

                TempData["success-notification"] = "The medical record has been saved and the appointment is now Completed.";
                return RedirectToAction(nameof(Details), new { id = record.Id });
            }
            catch (DbUpdateException)
            {
                // e.g. the unique index on AppointmentId: another request already saved a record for this visit
                DeleteFiles(saved);
                ModelState.AddModelError(string.Empty, "The record could not be saved. A record may already exist for this appointment.");
                return View(model);
            }
            catch
            {
                DeleteFiles(saved);   // never leave orphan files behind
                throw;
            }
        }

        // ------------------------------------------------------------------ Edit
        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var record = await GetOwnRecordAsync(id, tracked: false, cancellationToken);
            if (record is null)
                return NotFound();

            var blocked = CheckCanEdit(record);
            if (blocked is not null)
                return blocked;

            var model = new MedicalRecordFormVM
            {
                Id = record.Id,
                AppointmentId = record.AppointmentId,
                Diagnosis = record.Diagnosis,
                Symptoms = record.Symptoms,
                Notes = record.Notes,
                Prescriptions = (record.Prescriptions ?? new List<Prescription>())
                    .Select(p => new PrescriptionFormVM
                    {
                        MedicineName = p.MedicineName,
                        Dosage = p.Dosage,
                        Frequency = p.Frequency,
                        DurationDays = p.DurationDays
                    })
                    .ToList()
            };
            FillDisplay(model, record);

            return View(model);
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        [RequestSizeLimit(30_000_000)]
        public async Task<IActionResult> Edit(MedicalRecordFormVM model, CancellationToken cancellationToken)
        {
            // Ownership: a tampered Id of another doctor's record gives 404
            var record = await GetOwnRecordAsync(model.Id, tracked: true, cancellationToken);
            if (record is null)
                return NotFound();

            var blocked = CheckCanEdit(record);
            if (blocked is not null)
                return blocked;

            FillDisplay(model, record);

            var removeIds = model.RemoveAttachmentIds ?? new List<int>();
            var kept = record.Attachments.Count(a => !removeIds.Contains(a.Id));

            var uploads = GetUploads(model);
            await ValidateUploadsAsync(model, uploads, alreadyKept: kept, cancellationToken);
            if (!ModelState.IsValid)
                return View(model);

            var saved = new List<StoredFile>();
            List<Attachment> removed;
            try
            {
                foreach (var file in uploads)
                    saved.Add(await _storage.SaveAsync(file, cancellationToken));

                record.Diagnosis = model.Diagnosis.Trim();
                record.Symptoms = Clean(model.Symptoms);
                record.Notes = Clean(model.Notes);

                // Prescriptions: replace the whole list (rows removed from the loaded collection are deleted as orphans)
                record.Prescriptions.Clear();
                foreach (var row in model.Prescriptions)
                    record.Prescriptions.Add(ToPrescription(row));

                // Attachments: only ones that really belong to this record can be removed (ids from the form are not trusted)
                removed = record.Attachments.Where(a => removeIds.Contains(a.Id)).ToList();
                foreach (var attachment in removed)
                    record.Attachments.Remove(attachment);

                foreach (var file in saved)
                    record.Attachments.Add(ToAttachment(file));

                await _recordRepository.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                DeleteFiles(saved);
                ModelState.AddModelError(string.Empty, "The record could not be saved. Please try again.");
                return View(model);
            }
            catch
            {
                DeleteFiles(saved);
                throw;
            }

            // The database change succeeded, so it is now safe to delete the removed files from disk
            foreach (var attachment in removed)
                _storage.Delete(attachment.FilePath);

            TempData["success-notification"] = "The medical record has been updated.";
            return RedirectToAction(nameof(Details), new { id = record.Id });
        }

        // ------------------------------------------------------------------ Details
        public async Task<IActionResult> Details(int id, CancellationToken cancellationToken)
        {
            var record = await GetOwnRecordAsync(id, tracked: false, cancellationToken);
            if (record is null)
                return NotFound();

            var model = new DoctorMedicalRecordDetailsVM
            {
                Id = record.Id,
                AppointmentId = record.AppointmentId,
                StartsAt = record.Appointment is null ? null : AppointmentRules.StartsAt(record.Appointment),
                CreatedAt = record.CreatedAt,
                CanEdit = DoctorAppointmentRules.CanEditRecord(record, _clock.ClinicNow),
                PatientName = record.Patient.User.Name,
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

            return View(model);
        }

        // ------------------------------------------------------------------ Download
        public async Task<IActionResult> Download(int id, CancellationToken cancellationToken)
        {
            // Only the doctor who wrote the record can download its files (the patient has his own Download in the Patients area)
            var attachment = await _attachmentRepository.GetOneAsync(
                a => a.Id == id && a.MedicalRecord.Doctor.UserId == CurrentUserId,
                tracked: false,
                cancellationToken: cancellationToken);

            if (attachment is null)
                return NotFound();

            var path = _storage.ResolvePath(attachment.FilePath);
            if (path is null)
                return NotFound();

            if (!new FileExtensionContentTypeProvider().TryGetContentType(attachment.FileName, out var contentType))
                contentType = "application/octet-stream";

            Response.Headers["X-Content-Type-Options"] = "nosniff";
            return PhysicalFile(path, contentType, attachment.FileName);   // forces a download, never renders in the browser
        }


        // ------------------------------------------------------------------ 
        private Task<Appointment?> GetOwnAppointmentAsync(int id, bool tracked, CancellationToken cancellationToken) =>
            _appointmentRepository.GetOneAsync(
                a => a.Id == id && a.Doctor.UserId == CurrentUserId,
                include: query => query.Include(a => a.Patient).ThenInclude(p => p.User)
                                       .Include(a => a.MedicalRecord),
                tracked: tracked,
                cancellationToken: cancellationToken);

        private Task<MedicalRecord?> GetOwnRecordAsync(int id, bool tracked, CancellationToken cancellationToken) =>
            _recordRepository.GetOneAsync(
                r => r.Id == id && r.Doctor.UserId == CurrentUserId,
                include: query => query.Include(r => r.Appointment)
                                       .Include(r => r.Patient).ThenInclude(p => p.User)
                                       .Include(r => r.Prescriptions)
                                       .Include(r => r.Attachments),
                tracked: tracked,
                cancellationToken: cancellationToken);

        // A record can be written only once, for a Confirmed appointment whose time has started
        private IActionResult? CheckCanWrite(Appointment appointment)
        {
            if (appointment.MedicalRecord is not null)
            {
                TempData["error-notification"] = "This appointment already has a medical record.";
                return RedirectToAction(nameof(Details), new { id = appointment.MedicalRecord.Id });
            }

            if (!DoctorAppointmentRules.CanWriteRecord(appointment, _clock.ClinicNow))
            {
                TempData["error-notification"] = $"A medical record can only be written for a Confirmed appointment within {(int)DoctorAppointmentRules.WriteRecordWindow.TotalHours} hours of its start time.";
                return RedirectToAction("Details", "Appointments", new { area = "Doctors", id = appointment.Id });
            }

            return null;
        }

        private IActionResult? CheckCanEdit(MedicalRecord record)
        {
            if (!DoctorAppointmentRules.CanEditRecord(record, _clock.ClinicNow))
            {
                TempData["error-notification"] =
                    $"This medical record is locked. Editing is only allowed within {(int)DoctorAppointmentRules.EditRecordWindow.TotalHours} hours of creation.";
                return RedirectToAction(nameof(Details), new { id = record.Id });
            }

            return null;
        }

        private static void FillDisplay(MedicalRecordFormVM medicalRecordFormVM, Appointment appointment)
        {
            medicalRecordFormVM.PatientName = appointment.Patient.User.Name;
            medicalRecordFormVM.StartsAt = AppointmentRules.StartsAt(appointment);
        }

        private static void FillDisplay(MedicalRecordFormVM medicalRecordFormVM, MedicalRecord record)
        {
            medicalRecordFormVM.AppointmentId = record.AppointmentId;
            medicalRecordFormVM.PatientName = record.Patient.User.Name;
            medicalRecordFormVM.StartsAt = record.Appointment is null ? null : AppointmentRules.StartsAt(record.Appointment);
            medicalRecordFormVM.ExistingAttachments = (record.Attachments ?? new List<Attachment>())
                .Select(a => new AttachmentItemVM { Id = a.Id, FileName = a.FileName })
                .ToList();
        }

        // An empty file input posts nothing useful, so ignore zero-length entries
        private static List<IFormFile> GetUploads(MedicalRecordFormVM model) =>
            (model.NewFiles ?? new List<IFormFile>()).Where(f => f is { Length: > 0 }).ToList();

        private async Task ValidateUploadsAsync(MedicalRecordFormVM model, List<IFormFile> uploads, int alreadyKept, CancellationToken cancellationToken)
        {
            if (uploads.Count > MedicalFileStorage.MaxFilesPerUpload)
                ModelState.AddModelError(nameof(model.NewFiles), $"You can upload up to {MedicalFileStorage.MaxFilesPerUpload} files at a time.");

            if (alreadyKept + uploads.Count > MedicalFileStorage.MaxFilesPerRecord)
                ModelState.AddModelError(nameof(model.NewFiles), $"A record can have up to {MedicalFileStorage.MaxFilesPerRecord} files.");

            foreach (var file in uploads)
            {
                var error = await _storage.ValidateAsync(file, cancellationToken);
                if (error is not null)
                    ModelState.AddModelError(nameof(model.NewFiles), error);
            }
        }

        private void DeleteFiles(IEnumerable<StoredFile> files)
        {
            foreach (var file in files)
                _storage.Delete(file.StoredName);
        }

        private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();

        private static Prescription ToPrescription(PrescriptionFormVM row) => new()
        {
            MedicineName = row.MedicineName.Trim(),
            Dosage = row.Dosage.Trim(),
            Frequency = row.Frequency.Trim(),
            DurationDays = row.DurationDays
        };

        private static Attachment ToAttachment(StoredFile file) => new()
        {
            FileName = file.OriginalName,
            FilePath = file.StoredName,
            FileType = file.ContentType
        };
    }
}

