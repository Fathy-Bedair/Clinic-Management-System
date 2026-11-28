using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.Options;
using System.Security.Claims;

namespace Clinic_Management_System.Utilities
{
    public class ApplicationUserClaimsPrincipalFactory : UserClaimsPrincipalFactory<ApplicationUser, IdentityRole>
    {
        public ApplicationUserClaimsPrincipalFactory(
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IOptions<IdentityOptions> optionsAccessor)
            : base(userManager, roleManager, optionsAccessor)
        {
        }

        protected override async Task<ClaimsIdentity> GenerateClaimsAsync(ApplicationUser user)
        {
            var identity = await base.GenerateClaimsAsync(user);

            if (!string.IsNullOrWhiteSpace(user.Name))
                identity.AddClaim(new Claim(SD.ClaimFullName, user.Name));

            if (!string.IsNullOrWhiteSpace(user.ProfilePicture))
                identity.AddClaim(new Claim(SD.ClaimProfilePicture, user.ProfilePicture));

            return identity;
        }
    }

}
