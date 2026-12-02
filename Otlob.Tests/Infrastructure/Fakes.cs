using System.Collections.Concurrent;
using System.Net;
using System.Text.RegularExpressions;
using Otlob.Core.Exceptions;
using Otlob.Core.IServices;
using Otlob.Service.Payments;

namespace Otlob.Tests.Infrastructure
{
    public record SentEmail(string To, string Subject, string Html);

    public partial class FakeEmailService : IEmailService
    {
        private readonly ConcurrentQueue<SentEmail> _sent = new();

        public Task SendAsync(string to, string subject, string htmlBody)
        {
            _sent.Enqueue(new SentEmail(to, subject, htmlBody));
            return Task.CompletedTask;
        }

        public SentEmail? LastTo(string email, string subjectContains)
            => _sent.LastOrDefault(e => e.To == email && e.Subject.Contains(subjectContains, StringComparison.OrdinalIgnoreCase));

        // Reads a query-string value from the first link in the email.
        public static string QueryValue(SentEmail email, string key)
        {
            var href = WebUtility.HtmlDecode(LinkRegex().Match(email.Html).Groups[1].Value);
            var query = new Uri(href).Query.TrimStart('?').Split('&')
                                     .Select(p => p.Split('=', 2))
                                     .ToDictionary(p => p[0], p => Uri.UnescapeDataString(p[1]));
            return query[key];
        }

        [GeneratedRegex("href=\"([^\"]+)\"")]
        private static partial Regex LinkRegex();
    }

    // Stands in for Stripe's API. Webhook signatures are still checked with the real Stripe library.
    public class FakePaymentGateway(string webhookSecret) : IPaymentGateway
    {
        private int _nextId;

        public bool IsEnabled { get; set; } = true;
        public ConcurrentDictionary<string, long> Intents { get; } = new();
        public ConcurrentBag<string> Refunded { get; } = [];
        public ConcurrentBag<string> Cancelled { get; } = [];

        public Task<PaymentIntentResult> CreateOrUpdatePaymentIntentAsync(string? existingPaymentIntentId, long amountInMinorUnits, IDictionary<string, string> metadata)
        {
            if (!IsEnabled) throw new BadRequestException("Card payments are not configured.");

            var id = existingPaymentIntentId ?? $"pi_test_{Interlocked.Increment(ref _nextId)}";
            Intents[id] = amountInMinorUnits;
            return Task.FromResult(new PaymentIntentResult(id, $"{id}_secret_test"));
        }

        public Task CancelPaymentIntentAsync(string paymentIntentId)
        {
            Cancelled.Add(paymentIntentId);
            return Task.CompletedTask;
        }

        public Task RefundAsync(string paymentIntentId)
        {
            Refunded.Add(paymentIntentId);
            return Task.CompletedTask;
        }

        public PaymentWebhookEvent? ParseWebhookEvent(string json, string signatureHeader)
            => StripeWebhookParser.Parse(json, signatureHeader, webhookSecret);
    }
}
