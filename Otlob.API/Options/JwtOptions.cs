namespace Otlob.API.Options
{
    // Bound from the "Jwt" configuration section (Options Pattern). Validated at startup.
    public class JwtOptions
    {
        public const string SectionName = "Jwt";

        public string Issuer { get; set; } = string.Empty;
        public string Audience { get; set; } = string.Empty;

        // HMAC-SHA256 signing key, at least 32 bytes. Keep it out of source control (user secrets / environment).
        public string Key { get; set; } = string.Empty;

        // Lifetime of access tokens. Clients get new ones with the refresh token.
        public int ExpiryInMinutes { get; set; } = 30;

        public int RefreshTokenExpiryInDays { get; set; } = 14;
    }

    // Bound from "ClientApp": where the storefront runs, for links in emails.
    public class ClientAppOptions
    {
        public const string SectionName = "ClientApp";

        public string BaseUrl { get; set; } = "http://localhost:4200";
    }

    // Bound from "Storage": where uploaded files are kept on disk.
    public class StorageOptions
    {
        public const string SectionName = "Storage";

        // Relative paths are resolved against the content root.
        public string UploadsPath { get; set; } = "App_Data/uploads";

        public const string RequestPath = "/uploads";
    }

    // Bound from "RateLimiting".
    public class RateLimitingOptions
    {
        public const string SectionName = "RateLimiting";
        public const string AuthPolicy = "auth";

        // Requests per client IP per window for login, register, refresh and password endpoints.
        public int AuthPermitLimit { get; set; } = 10;
        public int AuthWindowSeconds { get; set; } = 60;
    }
}
