namespace Otlob.API.Helpers
{
    public static class JwtTokenGenerator
    {
        public static (string Token, DateTimeOffset ExpiresAt) GenerateToken(JwtOptions jwtOptions, AppUser user, IEnumerable<string> roles, DateTimeOffset now)
        {
            List<Claim> claims =
            [
                new Claim(ClaimTypes.NameIdentifier, user.Id),
                new Claim(ClaimTypes.Email, user.Email ?? string.Empty),
                new Claim(ClaimTypes.Name, user.UserName ?? string.Empty),
                new Claim(ClaimTypes.GivenName, user.DisplayName),
            ];
            claims.AddRange(roles.Select(role => new Claim(ClaimTypes.Role, role)));

            var expiresAt = now.AddMinutes(jwtOptions.ExpiryInMinutes);
            SecurityTokenDescriptor tokenDescriptor = new()
            {
                Issuer = jwtOptions.Issuer,
                Audience = jwtOptions.Audience,
                IssuedAt = now.UtcDateTime,
                NotBefore = now.UtcDateTime,
                Expires = expiresAt.UtcDateTime,
                SigningCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jwtOptions.Key)), SecurityAlgorithms.HmacSha256Signature),
                Subject = new ClaimsIdentity(claims),
            };
            JwtSecurityTokenHandler tokenHandler = new();
            SecurityToken securityToken = tokenHandler.CreateToken(tokenDescriptor);
            return (tokenHandler.WriteToken(securityToken), expiresAt);
        }
    }
}
