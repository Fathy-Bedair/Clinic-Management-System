using Microsoft.AspNetCore.Mvc;

namespace Clinic_Management_System.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = $"{SD.Super_Admin_Role},{SD.Admin_Role}")]
    public class SpecializationsController : Controller
    {
        private const int PageSize = 10;

        private readonly IRepository<Specialization> _specializationRepository;
        private readonly IRepository<Doctor> _doctorRepository;

        public SpecializationsController(
            IRepository<Specialization> specializationRepository,
            IRepository<Doctor> doctorRepository)
        {
            _specializationRepository = specializationRepository;
            _doctorRepository = doctorRepository;
        }

        // ------------------------------------------------------------------ Index
        public async Task<IActionResult> Index(string? search, int page = 1, CancellationToken cancellationToken = default)
        {
            var term = search?.Trim() ?? string.Empty;

            var (specializations, totalCount) = await _specializationRepository.GetPagedAsync(
                pageNumber: page,
                pageSize: PageSize,
                expression: term == "" ? null : s => s.Name.Contains(term),
                orderBy: query => query.OrderBy(s => s.Name),
                tracked: false,
                cancellationToken: cancellationToken);

            var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)PageSize));
            page = Math.Clamp(page, 1, totalPages);

            var pageList = specializations.ToList();
            var specIds = pageList.Select(s => s.Id).ToList();

            var doctorCounts = specIds.Count == 0
                ? new Dictionary<int, int>()
                : (await _doctorRepository.GetAsync(
                    d => specIds.Contains(d.SpecializationId),
                    tracked: false,
                    cancellationToken: cancellationToken))
                  .GroupBy(d => d.SpecializationId)
                  .ToDictionary(g => g.Key, g => g.Count());

            var model = new AdminSpecializationsIndexVM
            {
                Search = term == "" ? null : term,
                Page = page,
                TotalPages = totalPages,
                TotalCount = totalCount,
                Items = pageList.Select(s => new SpecializationListItemVM
                {
                    Id = s.Id,
                    Name = s.Name,
                    Description = s.Description,
                    DoctorsCount = doctorCounts.GetValueOrDefault(s.Id)
                }).ToList()
            };

            return View(model);
        }

        // ------------------------------------------------------------------ Create
        [HttpGet]
        public IActionResult Create()
        {
            return View(new SpecializationVM());
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Create(SpecializationVM model, CancellationToken cancellationToken)
        {
            await ValidateUniqueNameAsync(model, excludeId: null, cancellationToken);

            if (!ModelState.IsValid)
                return View(model);
            try
            {
                await _specializationRepository.AddAsync(new Specialization
                {
                    Name = model.Name.Trim(),
                    Description = Clean(model.Description)
                }, cancellationToken);
                await _specializationRepository.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(model.Name), "A specialization with this name already exists.");
                return View(model);
            }

            TempData["success-notification"] = "The specialization has been added.";
            return RedirectToAction(nameof(Index));
        }

        // ------------------------------------------------------------------ Edit
        [HttpGet]
        public async Task<IActionResult> Edit(int id, CancellationToken cancellationToken)
        {
            var specialization = await _specializationRepository.GetOneAsync(s => s.Id == id, tracked: false, cancellationToken: cancellationToken);
            if (specialization is null)
                return NotFound();

            return View(new SpecializationVM
            {
                Id = specialization.Id,
                Name = specialization.Name,
                Description = specialization.Description
            });
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Edit(SpecializationVM model, CancellationToken cancellationToken)
        {
            var specialization = await _specializationRepository.GetOneAsync(s => s.Id == model.Id, tracked: true, cancellationToken: cancellationToken);
            if (specialization is null)
                return NotFound();

            await ValidateUniqueNameAsync(model, excludeId: model.Id, cancellationToken);
            if (!ModelState.IsValid)
                return View(model);

            specialization.Name = model.Name.Trim();
            specialization.Description = Clean(model.Description);

            try
            {
                await _specializationRepository.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                ModelState.AddModelError(nameof(model.Name), "A specialization with this name already exists.");
                return View(model);
            }

            TempData["success-notification"] = "The specialization has been updated.";
            return RedirectToAction(nameof(Index));
        }

        // ------------------------------------------------------------------ Delete
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Delete(int id, CancellationToken cancellationToken)
        {
            var specialization = await _specializationRepository.GetOneAsync(s => s.Id == id, tracked: true, cancellationToken: cancellationToken);
            if (specialization is null)
                return NotFound();

            var doctorsCount = (await _doctorRepository.GetAsync(
                d => d.SpecializationId == id,
                tracked: false,
                cancellationToken: cancellationToken)).Count();

            if (doctorsCount > 0)
            {
                TempData["error-notification"] =
                    $"\"{specialization.Name}\" can't be deleted: {doctorsCount} doctor{(doctorsCount == 1 ? " belongs" : "s belong")} to it " +
                    "(inactive doctors count too). Move them to another specialization first.";
                return RedirectToAction(nameof(Index));
            }

            _specializationRepository.Delete(specialization);

            try
            {
                await _specializationRepository.CommitAsync(cancellationToken);
            }
            catch (DbUpdateException)
            {
                TempData["error-notification"] = "The specialization is in use and can't be deleted.";
                return RedirectToAction(nameof(Index));
            }

            TempData["success-notification"] = "The specialization has been deleted.";
            return RedirectToAction(nameof(Index));
        }


        // ------------------------------------------------------------------ helpers
        private async Task ValidateUniqueNameAsync(SpecializationVM model, int? excludeId, CancellationToken cancellationToken)
        {
            var name = model.Name?.Trim();
            if (string.IsNullOrEmpty(name))
                return;

            var duplicates = await _specializationRepository.GetAsync(
                s => s.Name == name && (excludeId == null || s.Id != excludeId),
                tracked: false,
                cancellationToken: cancellationToken);

            if (duplicates.Any())
                ModelState.AddModelError(nameof(model.Name), "A specialization with this name already exists.");
        }

        private static string? Clean(string? text) => string.IsNullOrWhiteSpace(text) ? null : text.Trim();
    }
}