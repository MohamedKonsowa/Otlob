using Stripe;

namespace Otlob.Service.Payments
{
    public class StripePaymentGateway(IOptions<PaymentOptions> options, ILogger<StripePaymentGateway> logger) : IPaymentGateway
    {
        private readonly PaymentOptions _options = options.Value;
        private StripeClient? _client;

        private StripeClient Client => _client ??= new StripeClient(_options.Stripe.SecretKey);

        public bool IsEnabled => true;

        public async Task<PaymentIntentResult> CreateOrUpdatePaymentIntentAsync(string? existingPaymentIntentId, long amountInMinorUnits, IDictionary<string, string> metadata)
        {
            var service = new PaymentIntentService(Client);
            try
            {
                if (existingPaymentIntentId is not null)
                {
                    var existing = await service.GetAsync(existingPaymentIntentId);
                    if (existing.Status == "succeeded")
                        throw new BadRequestException("This order has already been paid.");

                    // An intent that can still take a payment is reused; a cancelled one is replaced below.
                    if (existing.Status is "requires_payment_method" or "requires_confirmation" or "requires_action")
                    {
                        var updated = existing.Amount == amountInMinorUnits
                            ? existing
                            : await service.UpdateAsync(existing.Id, new PaymentIntentUpdateOptions { Amount = amountInMinorUnits });
                        return new PaymentIntentResult(updated.Id, updated.ClientSecret);
                    }
                }

                var created = await service.CreateAsync(new PaymentIntentCreateOptions
                {
                    Amount = amountInMinorUnits,
                    Currency = _options.Currency,
                    AutomaticPaymentMethods = new PaymentIntentAutomaticPaymentMethodsOptions { Enabled = true },
                    Metadata = new Dictionary<string, string>(metadata),
                });
                return new PaymentIntentResult(created.Id, created.ClientSecret);
            }
            catch (StripeException ex)
            {
                logger.LogError(ex, "Stripe failed to create or update a payment intent");
                throw new PaymentGatewayException("The payment provider couldn't start the payment. Try again.", ex);
            }
        }

        public async Task CancelPaymentIntentAsync(string paymentIntentId)
        {
            var service = new PaymentIntentService(Client);
            var intent = await service.GetAsync(paymentIntentId);
            if (intent.Status is "requires_payment_method" or "requires_confirmation" or "requires_action" or "requires_capture")
                await service.CancelAsync(paymentIntentId);
        }

        public async Task RefundAsync(string paymentIntentId)
        {
            try
            {
                await new RefundService(Client).CreateAsync(new RefundCreateOptions { PaymentIntent = paymentIntentId });
            }
            catch (StripeException ex)
            {
                logger.LogError(ex, "Stripe failed to refund payment intent {PaymentIntentId}", paymentIntentId);
                throw new PaymentGatewayException("The refund failed. Try again, or refund it from the Stripe dashboard.", ex);
            }
        }

        public PaymentWebhookEvent? ParseWebhookEvent(string json, string signatureHeader)
            => StripeWebhookParser.Parse(json, signatureHeader, _options.Stripe.WebhookSecret);
    }

    // Kept separate from the gateway so tests can verify real Stripe signatures without calling Stripe.
    public static class StripeWebhookParser
    {
        public static PaymentWebhookEvent? Parse(string json, string signatureHeader, string webhookSecret)
        {
            if (string.IsNullOrWhiteSpace(webhookSecret))
                throw new BadRequestException("Payment webhooks are not configured.");

            Event stripeEvent;
            try
            {
                // Don't reject events because the dashboard's webhook API version differs from the library's.
                stripeEvent = EventUtility.ConstructEvent(json, signatureHeader, webhookSecret, throwOnApiVersionMismatch: false);
            }
            catch (StripeException)
            {
                throw new BadRequestException("Invalid payment webhook signature.");
            }

            if (stripeEvent.Data.Object is not PaymentIntent intent)
                return null;

            return stripeEvent.Type switch
            {
                EventTypes.PaymentIntentSucceeded => new PaymentWebhookEvent(PaymentWebhookEventType.PaymentSucceeded, intent.Id, intent.AmountReceived),
                EventTypes.PaymentIntentPaymentFailed => new PaymentWebhookEvent(PaymentWebhookEventType.PaymentFailed, intent.Id, intent.AmountReceived),
                _ => null,
            };
        }
    }

    // Used when no Stripe key is configured: cash on delivery still works, card payments are refused.
    public class DisabledPaymentGateway : IPaymentGateway
    {
        private const string Message = "Card payments are not configured.";

        public bool IsEnabled => false;

        public Task<PaymentIntentResult> CreateOrUpdatePaymentIntentAsync(string? existingPaymentIntentId, long amountInMinorUnits, IDictionary<string, string> metadata)
            => throw new BadRequestException(Message);

        public Task CancelPaymentIntentAsync(string paymentIntentId) => Task.CompletedTask;

        public Task RefundAsync(string paymentIntentId) => throw new PaymentGatewayException(Message);

        public PaymentWebhookEvent? ParseWebhookEvent(string json, string signatureHeader) => throw new BadRequestException(Message);
    }
}
