namespace Otlob.Repository.Context.Seed
{
    public static class IdentitySeed
    {
        // Creates the roles, and an admin account when an email and password are configured (development only by default).
        public static async Task SeedAsync(UserManager<AppUser> userManager, RoleManager<IdentityRole> roleManager, string? adminEmail, string? adminPassword)
        {
            if (!await roleManager.RoleExistsAsync(Roles.Admin))
            {
                var roleResult = await roleManager.CreateAsync(new IdentityRole(Roles.Admin));
                ThrowIfFailed(roleResult, $"create the '{Roles.Admin}' role");
            }

            if (string.IsNullOrWhiteSpace(adminEmail) || string.IsNullOrWhiteSpace(adminPassword))
                return;

            var admin = await userManager.FindByEmailAsync(adminEmail);
            if (admin is null)
            {
                admin = new AppUser
                {
                    Email = adminEmail,
                    UserName = adminEmail,
                    DisplayName = "Admin",
                    EmailConfirmed = true,
                };

                ThrowIfFailed(await userManager.CreateAsync(admin, adminPassword), "create the seed admin user");
            }

            if (!await userManager.IsInRoleAsync(admin, Roles.Admin))
                ThrowIfFailed(await userManager.AddToRoleAsync(admin, Roles.Admin), "add the seed admin user to the Admin role");
        }

        private static void ThrowIfFailed(IdentityResult result, string action)
        {
            if (!result.Succeeded)
                throw new InvalidOperationException($"Could not {action}: {string.Join("; ", result.Errors.Select(e => e.Description))}");
        }
    }
}
