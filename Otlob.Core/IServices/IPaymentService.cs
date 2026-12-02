namespace Otlob.Core.IServices
{
    public interface IPaymentService
    {
        // Prepares a card payment for one of the buyer's unpaid card orders. The client completes it with Stripe.js.
        Task<OrderPayment> CreateOrUpdatePaymentAsync(int orderId, string buyerEmail);

        // Applies a payment-provider webhook to the matching order.
        Task HandleWebhookAsync(string json, string signatureHeader);
    }

    public record OrderPayment(int OrderId, string PaymentIntentId, string ClientSecret, long AmountInMinorUnits, string Currency);
}
