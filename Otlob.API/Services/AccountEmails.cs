using System.Net;
using Microsoft.AspNetCore.WebUtilities;

namespace Otlob.API.Services
{
    // Builds and sends the account emails. Links point at the storefront, which calls the API with the token.
    public class AccountEmails(
        IEmailService emailService,
        UserManager<AppUser> userManager,
        IOptions<ClientAppOptions> clientApp,
        ILogger<AccountEmails> logger)
    {
        public async Task SendEmailConfirmationAsync(AppUser user)
        {
            var token = EncodeToken(await userManager.GenerateEmailConfirmationTokenAsync(user));
            var link = BuildLink("/account/confirm-email", ("userId", user.Id), ("token", token));

            await SendAsync(user.Email!, "Confirm your Otlob email address", $"""
                <p>Hi {WebUtility.HtmlEncode(user.DisplayName)},</p>
                <p>Confirm your email address to finish setting up your Otlob account:</p>
                <p><a href="{WebUtility.HtmlEncode(link)}">Confirm my email</a></p>
                <p>If you didn't create an account, you can ignore this email.</p>
                """);
        }

        public async Task SendPasswordResetAsync(AppUser user)
        {
            var token = EncodeToken(await userManager.GeneratePasswordResetTokenAsync(user));
            var link = BuildLink("/account/reset-password", ("email", user.Email!), ("token", token));

            await SendAsync(user.Email!, "Reset your Otlob password", $"""
                <p>Hi {WebUtility.HtmlEncode(user.DisplayName)},</p>
                <p>Someone asked to reset the password for your Otlob account. If it was you, choose a new password here:</p>
                <p><a href="{WebUtility.HtmlEncode(link)}">Reset my password</a></p>
                <p>The link expires in 24 hours. If you didn't ask for this, you can ignore this email; your password won't change.</p>
                """);
        }

        // Tokens contain characters that aren't URL-safe, so they travel Base64Url-encoded.
        public static string EncodeToken(string token) => WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));

        public static string? DecodeToken(string encoded)
        {
            try
            {
                return Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(encoded));
            }
            catch (FormatException)
            {
                return null;
            }
        }

        private string BuildLink(string path, params (string Key, string Value)[] query)
        {
            var url = clientApp.Value.BaseUrl.TrimEnd('/') + path;
            foreach (var (key, value) in query)
                url = QueryHelpers.AddQueryString(url, key, value);
            return url;
        }

        // Email failures are logged, not thrown: the account action itself already succeeded.
        private async Task SendAsync(string to, string subject, string html)
        {
            try
            {
                await emailService.SendAsync(to, subject, html);
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Failed to send '{Subject}' email to {To}", subject, to);
            }
        }
    }
}
