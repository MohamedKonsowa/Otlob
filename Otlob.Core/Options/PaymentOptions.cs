namespace Otlob.Core.Options
{
    // Bound from the "Payments" configuration section.
    public class PaymentOptions
    {
        public const string SectionName = "Payments";

        // ISO currency code sent to the payment provider. Prices are stored in this currency.
        public string Currency { get; set; } = "egp";

        // Unpaid card orders are cancelled (and their stock released) after this many minutes.
        public int UnpaidOrderTimeoutMinutes { get; set; } = 60;

        public StripeSettings Stripe { get; set; } = new();

        public bool CardPaymentsEnabled => !string.IsNullOrWhiteSpace(Stripe.SecretKey);
    }

    public class StripeSettings
    {
        public string SecretKey { get; set; } = string.Empty;
        public string PublishableKey { get; set; } = string.Empty;
        public string WebhookSecret { get; set; } = string.Empty;
    }
}
