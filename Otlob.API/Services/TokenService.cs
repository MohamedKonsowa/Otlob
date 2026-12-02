using System.Security.Cryptography;

namespace Otlob.API.Services
{
    public record AuthTokens(string AccessToken, DateTimeOffset AccessTokenExpiresAt, string RefreshToken, DateTimeOffset RefreshTokenExpiresAt);

    // Issues short-lived JWT access tokens and rotating refresh tokens.
    public class TokenService(
        IOptions<JwtOptions> jwtOptions,
        UserManager<AppUser> userManager,
        IdentityContext identityContext,
        TimeProvider timeProvider,
        ILogger<TokenService> logger)
    {
        public async Task<AuthTokens> IssueAsync(AppUser user)
        {
            var now = timeProvider.GetUtcNow();
            var (refreshToken, refreshEntity) = CreateRefreshToken(user.Id, now);
            identityContext.RefreshTokens.Add(refreshEntity);
            await identityContext.SaveChangesAsync();

            return await CreateTokensAsync(user, now, refreshToken, refreshEntity.ExpiresAt);
        }

        public async Task<string> CreateAccessTokenAsync(AppUser user)
        {
            var roles = await userManager.GetRolesAsync(user);
            return JwtTokenGenerator.GenerateToken(jwtOptions.Value, user, roles, timeProvider.GetUtcNow()).Token;
        }

        // Swaps a valid refresh token for a new pair. Returns null if the token is unknown, expired or revoked.
        public async Task<(AppUser User, AuthTokens Tokens)?> RefreshAsync(string rawRefreshToken)
        {
            var now = timeProvider.GetUtcNow();
            var hash = Hash(rawRefreshToken);
            var stored = await identityContext.RefreshTokens.FirstOrDefaultAsync(t => t.TokenHash == hash);
            if (stored is null)
                return null;

            if (!stored.IsActive(now))
            {
                // A token that was already rotated is being used again: it may have been stolen,
                // so sign the user out everywhere.
                if (stored.ReplacedByTokenHash is not null)
                {
                    logger.LogWarning("Reuse of a rotated refresh token for user {UserId}; revoking all their sessions", stored.AppUserId);
                    await RevokeAllAsync(stored.AppUserId);
                }
                return null;
            }

            var user = await userManager.FindByIdAsync(stored.AppUserId);
            if (user is null || await userManager.IsLockedOutAsync(user))
                return null;

            var (newToken, newEntity) = CreateRefreshToken(user.Id, now);
            stored.RevokedAt = now;
            stored.ReplacedByTokenHash = newEntity.TokenHash;
            identityContext.RefreshTokens.Add(newEntity);
            await identityContext.SaveChangesAsync();

            return (user, await CreateTokensAsync(user, now, newToken, newEntity.ExpiresAt));
        }

        public async Task RevokeAsync(string rawRefreshToken)
        {
            var now = timeProvider.GetUtcNow();
            var hash = Hash(rawRefreshToken);
            await identityContext.RefreshTokens
                                 .Where(t => t.TokenHash == hash && t.RevokedAt == null)
                                 .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now));
        }

        // Signs the user out of every device, e.g. after a password change or reset.
        public async Task RevokeAllAsync(string userId)
        {
            var now = timeProvider.GetUtcNow();
            await identityContext.RefreshTokens
                                 .Where(t => t.AppUserId == userId && t.RevokedAt == null)
                                 .ExecuteUpdateAsync(set => set.SetProperty(t => t.RevokedAt, now));
        }

        private async Task<AuthTokens> CreateTokensAsync(AppUser user, DateTimeOffset now, string refreshToken, DateTimeOffset refreshExpiresAt)
        {
            var roles = await userManager.GetRolesAsync(user);
            var (accessToken, accessExpiresAt) = JwtTokenGenerator.GenerateToken(jwtOptions.Value, user, roles, now);
            return new AuthTokens(accessToken, accessExpiresAt, refreshToken, refreshExpiresAt);
        }

        private (string Raw, RefreshToken Entity) CreateRefreshToken(string userId, DateTimeOffset now)
        {
            var raw = Base64UrlEncoder.Encode(RandomNumberGenerator.GetBytes(64));
            return (raw, new RefreshToken
            {
                AppUserId = userId,
                TokenHash = Hash(raw),
                CreatedAt = now,
                ExpiresAt = now.AddDays(jwtOptions.Value.RefreshTokenExpiryInDays),
            });
        }

        private static string Hash(string raw) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(raw)));
    }
}
