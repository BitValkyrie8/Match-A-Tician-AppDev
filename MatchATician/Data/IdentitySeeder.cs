using System.Security.Claims;
using Microsoft.AspNetCore.Identity;

namespace MatchATician.Data
{
    public static class IdentitySeeder
    {
        public static async Task SeedAsync(IServiceProvider services, IConfiguration configuration)
        {
            using var scope = services.CreateScope();
            var roleManager = scope.ServiceProvider.GetRequiredService<RoleManager<IdentityRole>>();
            var userManager = scope.ServiceProvider.GetRequiredService<UserManager<IdentityUser>>();

            // 1. Create Voter and Admin roles
            foreach (var role in new[] { "Voter", "Admin" })
            {
                if (await roleManager.RoleExistsAsync(role)) continue;

                var roleResult = await roleManager.CreateAsync(new IdentityRole(role));
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not create the '{role}' role: {string.Join("; ", roleResult.Errors.Select(error => error.Description))}");
                }
            }

            // 2. Seed Demo Voter & Admin accounts for local testing and evaluation
            await EnsureUserAsync(userManager, "alex.reyes@voter.ph", "Voter#12345", "Alex Reyes", "Voter");
            await EnsureUserAsync(userManager, "admin@matchy.local", "Admin#12345", "Election Admin", "Admin");

            // 3. Also support an optional configured Admin via appsettings or environment variables
            var adminEmail = configuration["AdminUser:Email"] ?? Environment.GetEnvironmentVariable("MATCHATICIAN_ADMIN_EMAIL");
            var adminPassword = configuration["AdminUser:Password"] ?? Environment.GetEnvironmentVariable("MATCHATICIAN_ADMIN_PASSWORD");
            if (!string.IsNullOrWhiteSpace(adminEmail) && !string.IsNullOrWhiteSpace(adminPassword))
            {
                await EnsureUserAsync(userManager, adminEmail, adminPassword, "Election Admin", "Admin");
            }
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
                if (!result.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not create user '{email}': {string.Join("; ", result.Errors.Select(error => error.Description))}");
                }
            }

            if (!await userManager.IsInRoleAsync(user, role))
            {
                var roleResult = await userManager.AddToRoleAsync(user, role);
                if (!roleResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not assign '{role}' role to '{email}': {string.Join("; ", roleResult.Errors.Select(error => error.Description))}");
                }
            }

            var claims = await userManager.GetClaimsAsync(user);
            if (!claims.Any(c => c.Type == "DisplayName"))
            {
                await userManager.AddClaimAsync(user, new Claim("DisplayName", displayName));
            }
        }
    }
}