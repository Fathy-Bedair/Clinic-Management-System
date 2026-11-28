using Microsoft.AspNetCore.Identity;

namespace Clinic_Management_System.Utilities.DbInitializer
{
    public class DbInitializer : IDbInitializer
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<DbInitializer> _logger;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly IConfiguration _configuration;

        public DbInitializer(ApplicationDbContext context, ILogger<DbInitializer> logger, RoleManager<IdentityRole> roleManager, UserManager<ApplicationUser> userManager, IConfiguration configuration)
        {
            _context = context;
            _logger = logger;
            _roleManager = roleManager;
            _userManager = userManager;
            _configuration = configuration;
        }

        public async Task InitializeAsync()
        {
            try
            {
                // Apply any pending migrations
                var pendingMigrations = await _context.Database.GetPendingMigrationsAsync();
                if (pendingMigrations.Any())
                {
                    await _context.Database.MigrateAsync();
                }

                string[] roles = [SD.Super_Admin_Role, SD.Admin_Role, SD.Doctor_Role, SD.Patient_Role];
                foreach (var role in roles)
                {
                    if (!await _roleManager.RoleExistsAsync(role))
                    {
                        var roleResult = await _roleManager.CreateAsync(new IdentityRole(role));
                        if (!roleResult.Succeeded)
                        {
                            var errors = string.Join(", ", roleResult.Errors.Select(e => e.Description));
                            throw new InvalidOperationException($"Failed to create role '{role}': {errors}");
                        }
                    }
                }

                // Seed Super Admin user from User Secrets
                var adminEmail = _configuration["SuperAdmin:Email"];
                var adminPassword = _configuration["SuperAdmin:Password"];

                if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
                {
                    _logger.LogWarning("SuperAdmin credentials are not configured. Skipping SuperAdmin seeding.");
                    return;
                }

                // Seed a super admin user
                if (_userManager.FindByEmailAsync(adminEmail).GetAwaiter().GetResult() == null)
                {
                    var superAdmin = new ApplicationUser
                    {
                        UserName = "SuperAdmin",
                        Name = "Super Admin",
                        Email = adminEmail,
                        EmailConfirmed = true,
                        IsActive = true
                    };
                    var result = _userManager.CreateAsync(superAdmin, adminPassword).GetAwaiter().GetResult();
                    if (result.Succeeded)
                    {
                        _userManager.AddToRoleAsync(superAdmin, SD.Super_Admin_Role).GetAwaiter().GetResult();
                    }
                    else
                    {
                        var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                        _logger.LogError("Failed to seed SuperAdmin user: {Errors}", errors);
                    }

                    var addRoleResult = await _userManager.AddToRoleAsync(superAdmin, SD.Super_Admin_Role);
                    if (!addRoleResult.Succeeded)
                    {
                        var errors = string.Join(", ", addRoleResult.Errors.Select(e => e.Description));
                        throw new InvalidOperationException($"Failed to assign SuperAdmin role: {errors}");
                    }
                }
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while initializing the database.");
                throw;
            }
        }
    }
}
