namespace Otlob.API.Helpers
{
    public static class DatabaseInitializer
    {
        private const int MaxAttempts = 6;
        private static readonly TimeSpan RetryDelay = TimeSpan.FromSeconds(5);

        // Applies pending migrations for both contexts, then seeds the catalog, delivery methods, coupon and roles.
        // Retries for a while, because in Docker the database container may still be starting.
        public static async Task InitializeDatabaseAsync(this WebApplication app)
        {
            var logger = app.Services.GetRequiredService<ILogger<Program>>();

            for (var attempt = 1; attempt <= MaxAttempts; attempt++)
            {
                try
                {
                    await using var scope = app.Services.CreateAsyncScope();
                    var serviceProvider = scope.ServiceProvider;

                    var dbContext = serviceProvider.GetRequiredService<AppDbContext>();
                    await dbContext.Database.MigrateAsync();
                    await AppDbContextSeed.SeedAsync(dbContext);

                    var identityContext = serviceProvider.GetRequiredService<IdentityContext>();
                    await identityContext.Database.MigrateAsync();

                    await IdentitySeed.SeedAsync(
                        serviceProvider.GetRequiredService<UserManager<AppUser>>(),
                        serviceProvider.GetRequiredService<RoleManager<IdentityRole>>(),
                        app.Configuration["SeedAdmin:Email"],
                        app.Configuration["SeedAdmin:Password"]);
                    return;
                }
                catch (Exception ex) when (attempt < MaxAttempts && ex is Microsoft.Data.SqlClient.SqlException)
                {
                    logger.LogWarning("Database not reachable (attempt {Attempt} of {MaxAttempts}); retrying in {Delay}s", attempt, MaxAttempts, RetryDelay.TotalSeconds);
                    await Task.Delay(RetryDelay);
                }
                catch (Exception ex)
                {
                    logger.LogError(ex, "An error occurred while migrating or seeding the database.");
                    return;
                }
            }
        }
    }
}
