using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace MatchATician.Data
{
    public static class IdentitySeeder
    {
        public static async Task SeedAsync(IServiceProvider services)
        {
            using var scope = services.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

            // 1. Create Voter and Admin roles
            string[] roles = { "Voter", "Admin" };
            foreach (var role in roles)
            {
                if (!await roleManager.RoleExistsAsync(role))
                {
                    await roleManager.CreateAsync(new IdentityRole(role));
                }
            }

            // 2. Seed Demo Voter (from HTML blueprint)
            await EnsureUserAsync(userManager, "alex.reyes@voter.ph", "Voter#12345", "Alex Reyes", "Voter");

            // 3. Seed Demo Admin (from HTML blueprint)
            await EnsureUserAsync(userManager, "admin@matchy.local", "Admin#12345", "Election Admin", "Admin");
        }

        private static async Task EnsureUserAsync(
            UserManager<IdentityUser> userManager,
            string email,
            string password,
            string displayName,
            string role)
        {
            var user = await userManager.FindByEmailAsync(email);
            if (user == null)
            {
                user = new IdentityUser
                {
                    UserName = email,
                    Email = email,
                    EmailConfirmed = true
                };

                var result = await userManager.CreateAsync(user, password);
                if (!result.Succeeded) return;
            }

            if (!await userManager.IsInRoleAsync(user, role))
            {
                await userManager.AddToRoleAsync(user, role);
            }

            var claims = await userManager.GetClaimsAsync(user);
            if (!claims.Any(c => c.Type == "DisplayName"))
            {
                await userManager.AddClaimAsync(user, new Claim("DisplayName", displayName));
            }
        }
    }
}