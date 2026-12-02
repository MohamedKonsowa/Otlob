namespace Otlob.Core.IServices
{
    // The payment provider (Stripe). Swapped for a fake in tests.
    public interface IPaymentGateway
    {
        bool IsEnabled { get; }

        // Creates a payment intent, or updates the amount of an existing one that hasn't been paid yet.
        Task<PaymentIntentResult> CreateOrUpdatePaymentIntentAsync(string? existingPaymentIntentId, long amountInMinorUnits, IDictionary<string, string> metadata);

        // Stops an unpaid payment intent from being paid later. Best effort.
        Task CancelPaymentIntentAsync(string paymentIntentId);

        // Refunds a paid payment intent in full.
        Task RefundAsync(string paymentIntentId);

        // Verifies the webhook signature. Returns null for event types we don't handle.
        // Throws BadRequestException when the signature is invalid.
        PaymentWebhookEvent? ParseWebhookEvent(string json, string signatureHeader);
    }

    public record PaymentIntentResult(string PaymentIntentId, string ClientSecret);

    public enum PaymentWebhookEventType
    {
        PaymentSucceeded,
        PaymentFailed
    }

    public record PaymentWebhookEvent(PaymentWebhookEventType Type, string PaymentIntentId, long AmountReceived);
}
