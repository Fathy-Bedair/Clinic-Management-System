using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using System.Security.Claims;

namespace Clinic_Management_System.Areas.Admin.Controllers
{
    [Area("Admin")]
    [Authorize(Roles = SD.Super_Admin_Role)]
    public class AdminsController : Controller
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly ApplicationDbContext _context;

        public AdminsController(UserManager<ApplicationUser> userManager, ApplicationDbContext context)
        {
            _userManager = userManager;
            _context = context;
        }

        private string? CurrentUserId => User.FindFirstValue(ClaimTypes.NameIdentifier);

        // ------------------------------------------------------------------ Index
        public async Task<IActionResult> Index(string? search)
        {
            var term = search?.Trim() ?? string.Empty;
            var me = CurrentUserId;

            var superAdminIds = (await _userManager.GetUsersInRoleAsync(SD.Super_Admin_Role))
                .Select(u => u.Id)
                .ToHashSet();

            var admins = (await _userManager.GetUsersInRoleAsync(SD.Admin_Role))
                .Where(u => !superAdminIds.Contains(u.Id))
                .Where(u => term == ""
                            || u.Name.Contains(term, StringComparison.OrdinalIgnoreCase)
                            || (u.Email ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase))
                .OrderBy(u => u.Name)
                .Select(u => new AdminAccountListItemVM
                {
                    Id = u.Id,
                    Name = u.Name,
                    Email = u.Email ?? string.Empty,
                    Phone = u.PhoneNumber,
                    CreatedAt = u.CreatedAt,
                    IsActive = u.IsActive,
                    IsMe = u.Id == me
                })
                .ToList();

            return View(new AdminAccountsIndexVM
            {
                Search = term == "" ? null : term,
                Items = admins
            });
        }

            // ------------------------------------------------------------------ Create
            [HttpGet]
            public IActionResult Create()
            {
                return View(new AdminAccountCreateVM());
            }

            [HttpPost]
            [ValidateAntiForgeryToken]
            public async Task<IActionResult> Create(AdminAccountCreateVM model, CancellationToken cancellationToken)
            {
                if (!ModelState.IsValid)
                    return View(model);

                var email = model.Email.Trim();

                await using var transaction = await _context.Database.BeginTransactionAsync(cancellationToken);

                var user = new ApplicationUser
                {
                    UserName = email,
                    Email = email,
                    Name = model.Name.Trim(),
                    PhoneNumber = model.PhoneNumber.Trim(),
                    EmailConfirmed = true,
                    IsActive = true
                };

                var created = await _userManager.CreateAsync(user, model.TempPassword);
                if (!created.Succeeded)
                {
                    AddErrors(created);
                    return View(model);
                }

                var roleResult = await _userManager.AddToRoleAsync(user, SD.Admin_Role);
                if (!roleResult.Succeeded)
                {
                    AddErrors(roleResult);
                    return View(model);
                }

                await transaction.CommitAsync(cancellationToken);

                TempData["success-notification"] =
                    $"Admin account created for {user.Email}. Give them the temporary password so they can sign in.";
                return RedirectToAction(nameof(Index));
            }

        // ------------------------------------------------------------------ Deactivate / Activate
        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Deactivate(string id)
        {
            if (id == CurrentUserId)
            {
                TempData["error-notification"] = "You can't deactivate your own account.";
                return RedirectToAction(nameof(Index));
            }

            var user = await FindManageableAdminAsync(id);
            if (user is null)
                return NotFound();

            if (user.IsActive)
            {
                user.IsActive = false;
                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded)
                {
                    TempData["error-notification"] = "The admin could not be deactivated.";
                    return RedirectToAction(nameof(Index));
                }

                await _userManager.UpdateSecurityStampAsync(user);
            }

            TempData["success-notification"] = "The admin has been deactivated.";
            return RedirectToAction(nameof(Index));
        }

        [HttpPost]
        [ValidateAntiForgeryToken]
        public async Task<IActionResult> Activate(string id)
        {
            var user = await FindManageableAdminAsync(id);
            if (user is null)
                return NotFound();

            if (!user.IsActive)
            {
                user.IsActive = true;
                var result = await _userManager.UpdateAsync(user);
                if (!result.Succeeded)
                {
                    TempData["error-notification"] = "The admin could not be activated.";
                    return RedirectToAction(nameof(Index));
                }
            }

            TempData["success-notification"] = "The admin has been activated.";
            return RedirectToAction(nameof(Index));
        }


        // ------------------------------------------------------------------ helpers
        private async Task<ApplicationUser?> FindManageableAdminAsync(string id)
        {
            if (string.IsNullOrEmpty(id))
                return null;

            var user = await _userManager.FindByIdAsync(id);
            if (user is null)
                return null;

            if (!await _userManager.IsInRoleAsync(user, SD.Admin_Role))
                return null;

            if (await _userManager.IsInRoleAsync(user, SD.Super_Admin_Role))
                return null;

            return user;
        }

        private void AddErrors(IdentityResult result)
        {
            foreach (var error in result.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
        }
    }
    
}
