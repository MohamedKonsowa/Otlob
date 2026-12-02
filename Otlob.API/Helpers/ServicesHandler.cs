using System.Threading.RateLimiting;
using Microsoft.AspNetCore.Cors.Infrastructure;
using Microsoft.AspNetCore.HttpOverrides;

namespace Otlob.API.Helpers
{
    // Service registration. Configuration is read when options are first used (not while registering),
    // so values added later, e.g. by integration tests, are picked up.
    public static class ServicesHandler
    {
        public const string CorsPolicyName = "OtlobClients";

        public static IServiceCollection AddServices(this IServiceCollection services, IConfiguration configuration)
        {
            //Identity Services
            services.AddIdentity<AppUser, IdentityRole>(options =>
            {
                //options.Password.RequireDigit = true;
                //options.Password.RequireLowercase = true;
                //options.Password.RequireUppercase = true;
                //options.Password.RequireNonAlphanumeric = true;
                //options.Password.RequiredLength = 8;
                options.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(5);
                options.Lockout.MaxFailedAccessAttempts = 5;
                options.Lockout.AllowedForNewUsers = true;
                options.User.RequireUniqueEmail = true;
                options.SignIn.RequireConfirmedEmail = configuration.GetValue<bool>("Auth:RequireConfirmedEmail");
            }).AddEntityFrameworkStores<IdentityContext>()
              .AddDefaultTokenProviders();

            services.AddSingleton(TimeProvider.System);
            services.AddScoped<TokenService>();
            services.AddScoped<AccountEmails>();

            //Repositories & Services
            services.AddScoped<IUnitOfWork, UnitOfWork>();
            services.AddScoped<IBasketRepository, BasketRepository>();
            services.AddScoped<IInventoryRepository, InventoryRepository>();
            services.AddScoped<ICouponRepository, CouponRepository>();
            services.AddScoped<IOrderService, OrderService>();
            services.AddScoped<IPaymentService, PaymentService>();
            services.AddScoped<ICouponService, CouponService>();
            services.AddScoped<IReviewService, ReviewService>();
            services.AddHostedService<BasketCleanupService>();
            services.AddHostedService<OrderExpiryService>();

            //Entity update requests: cached columns updated in the background (EntityUpdateRequests package,
            //see docs/entity-update-requests.md). Only the properties listed here can be changed by requests.
            services.AddEntityUpdateRequests<AppDbContext>(updates => updates
                .BindConfiguration("EntityUpdates")
                .AddTarget<Product>(p => p.SoldQuantity, p => p.LastOrderedAt)
                .AddTarget<AppUser, IdentityContext>(u => u.OrdersCount, u => u.TotalSpent, u => u.LastOrderDate)
                .AddAppliedHandler<CatalogCacheOnEntityUpdates>());

            //Payments: Stripe when a secret key is configured, otherwise card payments are switched off
            services.AddOptions<PaymentOptions>().Bind(configuration.GetSection(PaymentOptions.SectionName));
            services.AddSingleton<IPaymentGateway>(sp => sp.GetRequiredService<IOptions<PaymentOptions>>().Value.CardPaymentsEnabled
                ? ActivatorUtilities.CreateInstance<StripePaymentGateway>(sp)
                : new DisabledPaymentGateway());

            //Email: SMTP when a host is configured, otherwise emails are saved as files
            services.AddOptions<EmailOptions>()
                    .Bind(configuration.GetSection(EmailOptions.SectionName))
                    .PostConfigure<IHostEnvironment>((options, environment) =>
                        options.PickupDirectory = Path.GetFullPath(Path.Combine(environment.ContentRootPath, options.PickupDirectory)));
            services.AddSingleton<IEmailService>(sp => sp.GetRequiredService<IOptions<EmailOptions>>().Value.SmtpConfigured
                ? ActivatorUtilities.CreateInstance<SmtpEmailService>(sp)
                : ActivatorUtilities.CreateInstance<PickupDirectoryEmailService>(sp));

            //Uploaded files and cache
            services.AddOptions<StorageOptions>().Bind(configuration.GetSection(StorageOptions.SectionName));
            services.AddSingleton<IFileStorage, LocalFileStorage>();
            services.AddOutputCache(options =>
                options.AddPolicy(OutputCacheCatalogCache.PolicyName, policy => policy.Expire(TimeSpan.FromMinutes(5)).Tag(OutputCacheCatalogCache.Tag)));
            services.AddSingleton<ICatalogCache, OutputCacheCatalogCache>();

            services.AddOptions<ClientAppOptions>().Bind(configuration.GetSection(ClientAppOptions.SectionName));

            //Errors are returned as RFC 7807 problem details
            services.AddExceptionHandler<GlobalExceptionHandler>();
            services.AddProblemDetails();

            services.AddHealthChecks()
                    .AddDbContextCheck<AppDbContext>("app-database")
                    .AddDbContextCheck<IdentityContext>("identity-database");

            // Behind a reverse proxy (e.g. the Docker setup), use the client's IP and scheme.
            services.Configure<ForwardedHeadersOptions>(options =>
            {
                options.ForwardedHeaders = ForwardedHeaders.XForwardedFor | ForwardedHeaders.XForwardedProto;
                options.KnownNetworks.Clear();
                options.KnownProxies.Clear();
            });

            return services;
        }

        public static IServiceCollection AddDbContexts(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddDbContext<AppDbContext>(options =>
            {
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection"));
            });
            services.AddDbContext<IdentityContext>(options =>
            {
                options.UseSqlServer(configuration.GetConnectionString("DefaultConnection"));
            });
            return services;
        }

        public static IServiceCollection AddJwtAuthentication(this IServiceCollection services, IConfiguration configuration)
        {
            //Options Pattern, checked when the app starts
            services.AddOptions<JwtOptions>()
                    .Bind(configuration.GetSection(JwtOptions.SectionName))
                    .Validate(o => Encoding.UTF8.GetByteCount(o.Key) >= 32,
                        "Jwt:Key must be at least 32 bytes. For local development run: dotnet user-secrets set \"Jwt:Key\" \"<a long random string>\" --project Otlob.API")
                    .Validate(o => !string.IsNullOrWhiteSpace(o.Issuer) && !string.IsNullOrWhiteSpace(o.Audience), "Jwt:Issuer and Jwt:Audience are required.")
                    .Validate(o => o.ExpiryInMinutes > 0 && o.RefreshTokenExpiryInDays > 0, "Jwt expiry settings must be positive.")
                    .ValidateOnStart();

            // AddIdentity makes cookies the default scheme; switch every default to JWT bearer so [Authorize] reads the token.
            services.AddAuthentication(options =>
            {
                options.DefaultScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
            }).AddJwtBearer();

            services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
                    .Configure<IOptions<JwtOptions>>((bearer, jwt) =>
                    {
                        bearer.TokenValidationParameters = new()
                        {
                            ValidateIssuer = true,
                            ValidIssuer = jwt.Value.Issuer,
                            ValidateAudience = true,
                            ValidAudience = jwt.Value.Audience,
                            ValidateLifetime = true,
                            ValidateIssuerSigningKey = true,
                            IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwt.Value.Key)),
                            // Access tokens are short-lived, so keep the default 5-minute tolerance small.
                            ClockSkew = TimeSpan.FromSeconds(30),
                        };
                    });

            return services;
        }

        public static IServiceCollection AddRateLimiting(this IServiceCollection services, IConfiguration configuration)
        {
            services.AddOptions<RateLimitingOptions>().Bind(configuration.GetSection(RateLimitingOptions.SectionName));

            services.AddRateLimiter(options =>
            {
                options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;

                // Per client IP, to slow down password guessing and account spam.
                options.AddPolicy(RateLimitingOptions.AuthPolicy, context =>
                {
                    var settings = context.RequestServices.GetRequiredService<IOptions<RateLimitingOptions>>().Value;
                    return RateLimitPartition.GetFixedWindowLimiter(
                        context.Connection.RemoteIpAddress?.ToString() ?? "unknown",
                        _ => new FixedWindowRateLimiterOptions
                        {
                            PermitLimit = settings.AuthPermitLimit,
                            Window = TimeSpan.FromSeconds(settings.AuthWindowSeconds),
                            QueueLimit = 0,
                        });
                });

                options.OnRejected = async (context, cancellationToken) =>
                {
                    if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out var retryAfter))
                        context.HttpContext.Response.Headers.RetryAfter = ((int)Math.Ceiling(retryAfter.TotalSeconds)).ToString();

                    var problemDetails = context.HttpContext.RequestServices.GetRequiredService<IProblemDetailsService>();
                    await problemDetails.WriteAsync(new ProblemDetailsContext
                    {
                        HttpContext = context.HttpContext,
                        ProblemDetails =
                        {
                            Status = StatusCodes.Status429TooManyRequests,
                            Title = "Too many requests",
                            Detail = "Too many attempts. Wait a minute and try again.",
                        },
                    });
                };
            });

            return services;
        }

        public static IServiceCollection AddSwaggerWithJwt(this IServiceCollection services)
        {
            services.AddEndpointsApiExplorer();
            services.AddSwaggerGen(options =>
            {
                options.SwaggerDoc("v1", new OpenApiInfo { Title = "Otlob API", Version = "v1" });

                // Adds an "Authorize" button to Swagger UI: paste the token from /api/account/login.
                var bearerScheme = new OpenApiSecurityScheme
                {
                    Name = "Authorization",
                    Type = SecuritySchemeType.Http,
                    Scheme = "bearer",
                    BearerFormat = "JWT",
                    In = ParameterLocation.Header,
                    Description = "Paste the JWT from the login or register response.",
                    Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" },
                };
                options.AddSecurityDefinition("Bearer", bearerScheme);
                options.AddSecurityRequirement(new OpenApiSecurityRequirement { { bearerScheme, Array.Empty<string>() } });
            });

            return services;
        }

        public static IServiceCollection AddCorsPolicy(this IServiceCollection services)
        {
            services.AddCors();
            services.AddOptions<CorsOptions>().Configure<IConfiguration>((options, configuration) =>
            {
                var allowedOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
                options.AddPolicy(CorsPolicyName, policy =>
                {
                    policy.WithOrigins(allowedOrigins)
                          .AllowAnyHeader()
                          .AllowAnyMethod()
                          .WithExposedHeaders("Retry-After");
                });
            });

            return services;
        }
    }
}
