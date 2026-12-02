using MailKit.Net.Smtp;
using MailKit.Security;
using MimeKit;

namespace Otlob.Service.Email
{
    // Bound from the "Email" configuration section.
    public class EmailOptions
    {
        public const string SectionName = "Email";

        public string FromAddress { get; set; } = "no-reply@otlob.local";
        public string FromName { get; set; } = "Otlob";

        // When Host is empty, emails are written to PickupDirectory instead of being sent.
        public string Host { get; set; } = string.Empty;
        public int Port { get; set; } = 587;
        public string UserName { get; set; } = string.Empty;
        public string Password { get; set; } = string.Empty;
        public bool UseStartTls { get; set; } = true;

        public string PickupDirectory { get; set; } = "App_Data/emails";

        public bool SmtpConfigured => !string.IsNullOrWhiteSpace(Host);
    }

    public class SmtpEmailService(IOptions<EmailOptions> options, ILogger<SmtpEmailService> logger) : IEmailService
    {
        public async Task SendAsync(string to, string subject, string htmlBody)
        {
            var settings = options.Value;

            var message = new MimeMessage();
            message.From.Add(new MailboxAddress(settings.FromName, settings.FromAddress));
            message.To.Add(MailboxAddress.Parse(to));
            message.Subject = subject;
            message.Body = new BodyBuilder { HtmlBody = htmlBody }.ToMessageBody();

            using var client = new SmtpClient();
            await client.ConnectAsync(settings.Host, settings.Port, settings.UseStartTls ? SecureSocketOptions.StartTls : SecureSocketOptions.Auto);
            if (!string.IsNullOrEmpty(settings.UserName))
                await client.AuthenticateAsync(settings.UserName, settings.Password);
            await client.SendAsync(new MailKit.SendRequest(message));
            await client.DisconnectAsync(true);

            logger.LogInformation("Sent email '{Subject}' to {To}", subject, to);
        }
    }

    // Development fallback: saves each email as an .html file so links (password reset, email confirmation) can be opened by hand.
    public class PickupDirectoryEmailService(IOptions<EmailOptions> options, ILogger<PickupDirectoryEmailService> logger) : IEmailService
    {
        public async Task SendAsync(string to, string subject, string htmlBody)
        {
            var directory = Path.GetFullPath(options.Value.PickupDirectory);
            Directory.CreateDirectory(directory);

            var fileName = $"{DateTime.UtcNow:yyyyMMdd-HHmmss-fff}-{Guid.NewGuid():N}.html";
            var path = Path.Combine(directory, fileName);
            var document = $"<!-- To: {System.Net.WebUtility.HtmlEncode(to)} -->\n<!-- Subject: {System.Net.WebUtility.HtmlEncode(subject)} -->\n{htmlBody}";
            await File.WriteAllTextAsync(path, document);

            logger.LogInformation("Email '{Subject}' to {To} saved to {Path}", subject, to, path);
        }
    }
}
