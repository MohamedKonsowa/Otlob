using EntityUpdateRequests;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Otlob.API;
using Otlob.Core.IServices;
using Otlob.Repository.Context;

namespace Otlob.Tests.Infrastructure
{
    // Runs the real API in memory against a throwaway SQL Server database.
    // Locally that's LocalDB; set OTLOB_TEST_SQL (a connection string without a database) to use another server, e.g. in CI.
    public class OtlobApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
    {
        public const string AdminEmail = "admin@tests.local";
        public const string AdminPassword = "Test-Admin-123!";
        public const string WebhookSecret = "whsec_integration_tests_only";

        private readonly string _databaseName = $"OtlobTests_{Guid.NewGuid():N}";
        private readonly string _scratchPath = Path.Combine(Path.GetTempPath(), "otlob-tests", Guid.NewGuid().ToString("N"));

        public FakeEmailService Emails { get; } = new();
        public FakePaymentGateway Payments { get; } = new(WebhookSecret);

        public string ConnectionString { get; }
        public string UploadsPath => Path.Combine(_scratchPath, "uploads");

        protected virtual int AuthPermitLimit => 100_000;

        public OtlobApiFactory()
        {
            var server = Environment.GetEnvironmentVariable("OTLOB_TEST_SQL")
                ?? @"Server=(localdb)\MSSQLLocalDB;Trusted_Connection=True;TrustServerCertificate=True";
            ConnectionString = $"{server.TrimEnd(';')};Database={_databaseName}";
        }

        protected override void ConfigureWebHost(IWebHostBuilder builder)
        {
            builder.UseEnvironment("Development");

            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:DefaultConnection"] = ConnectionString,
                ["Jwt:Key"] = "integration-tests-signing-key-0123456789-abcdefghijklmnopqrstuvwxyz",
                ["SeedAdmin:Email"] = AdminEmail,
                ["SeedAdmin:Password"] = AdminPassword,
                ["RateLimiting:AuthPermitLimit"] = AuthPermitLimit.ToString(),
                ["Storage:UploadsPath"] = UploadsPath,
                ["Payments:Stripe:WebhookSecret"] = WebhookSecret,
                // Tests run the entity update processor themselves; keep the background worker out of the way.
                ["EntityUpdates:PollInterval"] = "01:00:00",
                ["Serilog:MinimumLevel:Default"] = "Warning",
                ["Serilog:WriteTo:1:Args:path"] = Path.Combine(_scratchPath, "logs", "otlob-.log"),
            }));

            builder.ConfigureTestServices(services =>
            {
                services.RemoveAll<IEmailService>();
                services.AddSingleton<IEmailService>(Emails);
                services.RemoveAll<IPaymentGateway>();
                services.AddSingleton<IPaymentGateway>(Payments);
            });
        }

        // Starting the server applies the migrations and seeds the database.
        public Task InitializeAsync()
        {
            _ = Server;
            return Task.CompletedTask;
        }

        async Task IAsyncLifetime.DisposeAsync()
        {
            await DisposeAsync();

            var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlServer(ConnectionString).Options;
            await using (var context = new AppDbContext(options))
                await context.Database.EnsureDeletedAsync();

            if (Directory.Exists(_scratchPath))
                Directory.Delete(_scratchPath, recursive: true);
        }

        public async Task<T> WithServiceAsync<TService, T>(Func<TService, Task<T>> action) where TService : notnull
        {
            await using var scope = Services.CreateAsyncScope();
            return await action(scope.ServiceProvider.GetRequiredService<TService>());
        }

        public async Task WithDbAsync(Func<AppDbContext, Task> action)
        {
            await using var scope = Services.CreateAsyncScope();
            await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
        }

        // Applies every pending entity update request, as the background worker would.
        public Task<EntityUpdateBatchResult> ProcessEntityUpdatesAsync()
            => Services.GetRequiredService<IEntityUpdateRequestProcessor>().ProcessPendingAsync(maxRequests: 100_000);
    }

    // All API tests share one app and database (created once), and run one after another.
    [CollectionDefinition(Name)]
    public class ApiCollection : ICollectionFixture<OtlobApiFactory>
    {
        public const string Name = "Api";
    }
}
