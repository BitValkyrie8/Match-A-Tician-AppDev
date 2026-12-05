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

            var adminEmail = configuration["AdminUser:Email"] ?? Environment.GetEnvironmentVariable("MATCHATICIAN_ADMIN_EMAIL");
            var adminPassword = configuration["AdminUser:Password"] ?? Environment.GetEnvironmentVariable("MATCHATICIAN_ADMIN_PASSWORD");
            if (string.IsNullOrWhiteSpace(adminEmail) && string.IsNullOrWhiteSpace(adminPassword)) return;
            if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
            {
                throw new InvalidOperationException("Configure both AdminUser:Email and AdminUser:Password to seed an admin account.");
            }

            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin == null)
            {
                admin = new IdentityUser { UserName = adminEmail, Email = adminEmail, EmailConfirmed = true };
                var createResult = await userManager.CreateAsync(admin, adminPassword);
                if (!createResult.Succeeded)
                {
                    throw new InvalidOperationException(
                        $"Could not create the configured admin account: {string.Join("; ", createResult.Errors.Select(error => error.Description))}");
                }
            }

            if (!await userManager.IsInRoleAsync(admin, "Admin"))
            {
                var assignment = await userManager.AddToRoleAsync(admin, "Admin");
                if (!assignment.Succeeded)
                    throw new InvalidOperationException("Could not assign the Admin role to the configured admin account.");
            }
        }
    }
}
