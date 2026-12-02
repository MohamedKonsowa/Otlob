namespace Otlob.API.Controllers.Dtos.AccountDtos
{
    public class RefreshTokenDto
    {
        [Required]
        public string RefreshToken { get; set; } = string.Empty;
    }

    public class ChangePasswordDto
    {
        [Required]
        public string CurrentPassword { get; set; } = string.Empty;

        [Required]
        public string NewPassword { get; set; } = string.Empty;
    }

    public class ForgotPasswordDto
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;
    }

    public class ResetPasswordDto
    {
        [Required, EmailAddress]
        public string Email { get; set; } = string.Empty;

        // The token from the reset link, as it appears in the link.
        [Required]
        public string Token { get; set; } = string.Empty;

        [Required]
        public string NewPassword { get; set; } = string.Empty;
    }

    public class ConfirmEmailDto
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        // The token from the confirmation link, as it appears in the link.
        [Required]
        public string Token { get; set; } = string.Empty;
    }
}
