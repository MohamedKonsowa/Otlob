using Microsoft.Extensions.FileProviders;
using Serilog;

namespace Otlob.API
{
    public class Program
    {
        public static async Task Main(string[] args)
        {
            var builder = WebApplication.CreateBuilder(args);

            // Logging: console + rolling files, configured in the "Serilog" section.
            builder.Host.UseSerilog((context, services, logger) => logger
                .ReadFrom.Configuration(context.Configuration)
                .ReadFrom.Services(services)
                .Enrich.FromLogContext());

            // Add services to the container.

            builder.Services.AddControllers()
                            .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

            builder.Services.AddSwaggerWithJwt();
            builder.Services.AddServices(builder.Configuration);
            builder.Services.AddDbContexts(builder.Configuration);
            builder.Services.AddJwtAuthentication(builder.Configuration);
            builder.Services.AddRateLimiting(builder.Configuration);
            builder.Services.AddCorsPolicy();

            var app = builder.Build();

            await app.InitializeDatabaseAsync();

            // Configure the HTTP request pipeline.
            if (app.Configuration.GetValue<bool>("ForwardedHeaders:Enabled"))
                app.UseForwardedHeaders();

            app.UseSerilogRequestLogging();
            app.UseExceptionHandler();
            app.UseStatusCodePages();

            if (app.Environment.IsDevelopment() || app.Configuration.GetValue<bool>("Swagger:Enabled"))
            {
                app.UseSwagger();
                app.UseSwaggerUI();
            }

            app.UseHttpsRedirection();

            // wwwroot (placeholder images) and uploaded product images.
            app.UseStaticFiles();
            var uploadsPath = app.Services.GetRequiredService<IFileStorage>() is LocalFileStorage storage ? storage.RootPath : null;
            if (uploadsPath is not null)
            {
                Directory.CreateDirectory(uploadsPath);
                app.UseStaticFiles(new StaticFileOptions
                {
                    FileProvider = new PhysicalFileProvider(uploadsPath),
                    RequestPath = StorageOptions.RequestPath,
                });
            }

            app.UseCors(ServicesHandler.CorsPolicyName);
            app.UseRateLimiter();

            app.UseAuthentication();
            app.UseAuthorization();

            app.UseOutputCache();

            app.MapHealthChecks("/health");
            app.MapControllers();

            app.Run();
        }
    }
}
