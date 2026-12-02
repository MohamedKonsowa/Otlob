namespace Otlob.API.Controllers.Dtos.AccountDtos
{
    public class RegisterDto
    {
        [Required, StringLength(100, MinimumLength = 2)]
        public string DisplayName { get; set; } = string.Empty;

        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        // Complexity rules are enforced by ASP.NET Core Identity's password options.
        [Required]
        public string Password { get; set; } = string.Empty;
    }
}
