namespace Otlob.API.Controllers
{
    public class PaymentsController(IPaymentService paymentService, IPaymentGateway paymentGateway, IOptions<PaymentOptions> paymentOptions) : BaseApiController
    {
        // What the storefront needs to show the card option and load Stripe.js.
        [HttpGet("config")]
        public ActionResult<PaymentConfigDto> GetConfig() => new PaymentConfigDto
        {
            CardPaymentsEnabled = paymentGateway.IsEnabled,
            PublishableKey = paymentGateway.IsEnabled ? paymentOptions.Value.Stripe.PublishableKey : null,
            Currency = paymentOptions.Value.Currency,
        };

        // Creates (or reuses) the Stripe payment intent for one of your unpaid card orders.
        // Confirm it in the browser with stripe.confirmPayment using the client secret.
        [Authorize]
        [HttpPost("{orderId:int}")]
        public async Task<ActionResult<OrderPaymentDto>> CreatePayment(int orderId)
        {
            var payment = await paymentService.CreateOrUpdatePaymentAsync(orderId, CurrentUserEmail);
            return Ok(new OrderPaymentDto
            {
                OrderId = payment.OrderId,
                PaymentIntentId = payment.PaymentIntentId,
                ClientSecret = payment.ClientSecret,
                Amount = payment.AmountInMinorUnits / 100m,
                Currency = payment.Currency,
            });
        }

        // Stripe calls this with payment_intent.succeeded / payment_intent.payment_failed events.
        // The Stripe-Signature header is verified with Payments:Stripe:WebhookSecret.
        [HttpPost("webhook")]
        public async Task<IActionResult> Webhook()
        {
            using var reader = new StreamReader(Request.Body);
            var json = await reader.ReadToEndAsync();

            await paymentService.HandleWebhookAsync(json, Request.Headers["Stripe-Signature"].ToString());
            return Ok();
        }
    }
}
