namespace Otlob.API.Controllers.Dtos.AccountDtos
{
    // Returned by register, login, refresh and change-password.
    public class UserDto
    {
        public string Email { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public bool EmailConfirmed { get; set; }
        public IReadOnlyList<string> Roles { get; set; } = [];

        // Short-lived JWT for the Authorization header.
        public string Token { get; set; } = string.Empty;
        public DateTimeOffset TokenExpiresAt { get; set; }

        // Exchange at POST /api/account/refresh for a new pair before or after the access token expires.
        public string RefreshToken { get; set; } = string.Empty;
        public DateTimeOffset RefreshTokenExpiresAt { get; set; }
    }

    // GET /api/account
    public class CurrentUserDto
    {
        public string Email { get; set; } = string.Empty;
        public string DisplayName { get; set; } = string.Empty;
        public bool EmailConfirmed { get; set; }
        public IReadOnlyList<string> Roles { get; set; } = [];

        // Updated in the background by entity update requests; cancelled orders don't count.
        public int OrdersCount { get; set; }
        public decimal TotalSpent { get; set; }
        public DateTimeOffset? LastOrderDate { get; set; }
    }
}
