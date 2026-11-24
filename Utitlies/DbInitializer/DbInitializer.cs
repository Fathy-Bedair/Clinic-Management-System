using Microsoft.AspNetCore.Identity;

namespace Clinic_Management_System.Utitlies.DbInitializer
{
    public class DbInitializer : IDbInitializer
    {
        private readonly ApplicationDbContext _context;
        private readonly ILogger<DbInitializer> _logger;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly UserManager<ApplicationUser> _userManager;

        public DbInitializer(ApplicationDbContext context, ILogger<DbInitializer> logger, RoleManager<IdentityRole> roleManager, UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _logger = logger;
            _roleManager = roleManager;
            _userManager = userManager;
        }

        public void Initialize()
        {
            try
            {
                // Apply any pending migrations
                if (_context.Database.GetPendingMigrations().Any())
                    _context.Database.Migrate();

                // Seed roles
                if (!_roleManager.RoleExistsAsync(SD.Super_Admin_Role).GetAwaiter().GetResult())
                {
                    _roleManager.CreateAsync(new IdentityRole(SD.Super_Admin_Role)).GetAwaiter().GetResult();
                }
                if (!_roleManager.RoleExistsAsync(SD.Admin_Role).Result)
                {
                    _roleManager.CreateAsync(new IdentityRole(SD.Admin_Role)).GetAwaiter().GetResult();
                }
                if (!_roleManager.RoleExistsAsync(SD.Doctor_Role).Result)
                {
                    _roleManager.CreateAsync(new IdentityRole(SD.Doctor_Role)).GetAwaiter().GetResult();
                }
                if (!_roleManager.RoleExistsAsync(SD.Patient_Role).Result)
                {
                    _roleManager.CreateAsync(new IdentityRole(SD.Patient_Role)).GetAwaiter().GetResult();
                }
                // Seed a super admin user
                if (_userManager.FindByEmailAsync("superadmin@gmail.com").Result == null)
                {
                    var superAdmin = new ApplicationUser
                    {
                        UserName = "SuperAdmin",
                        Email = "superadmin@gmail.com",
                        EmailConfirmed = true
                    };
                    _userManager.CreateAsync(superAdmin, "SuperAdmin@123").GetAwaiter().GetResult();
                    _userManager.AddToRoleAsync(superAdmin, SD.Super_Admin_Role).GetAwaiter().GetResult();
                }
            }
            catch (Exception ex)
            {
                _logger.LogError($"Error: {ex.Message}");
            }
        }
    }
}
