namespace Otlob.Core.Entities.Identity
{
    // Only a SHA-256 hash of the token is stored; the raw value is given to the client once.
    public class RefreshToken
    {
        public int Id { get; set; }
        public string AppUserId { get; set; } = string.Empty;
        public string TokenHash { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset ExpiresAt { get; set; }
        public DateTimeOffset? RevokedAt { get; set; }

        // Set when the token is rotated, so reuse of an old token can be detected.
        public string? ReplacedByTokenHash { get; set; }

        public bool IsActive(DateTimeOffset now) => RevokedAt is null && now < ExpiresAt;
    }
}
