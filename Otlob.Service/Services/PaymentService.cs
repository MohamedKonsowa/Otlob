namespace Otlob.Service.Services
{
    public class PaymentService(
        IUnitOfWork unitOfWork,
        IPaymentGateway paymentGateway,
        IOptions<PaymentOptions> paymentOptions,
        ILogger<PaymentService> logger) : IPaymentService
    {
        private IGenericRepository<Order> Orders => unitOfWork.Repository<Order>();

        public static long ToMinorUnits(decimal amount) => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

        public async Task<OrderPayment> CreateOrUpdatePaymentAsync(int orderId, string buyerEmail)
        {
            var order = await Orders.GetEntityWithSpecAsync(new OrderWithItemsAndDeliverySpecification(orderId, buyerEmail))
                ?? throw new NotFoundException($"Order {orderId} was not found.");

            if (!OrderStatusRules.AwaitsCardPayment(order))
                throw new BadRequestException(order.PaymentMethod == PaymentMethod.Card
                    ? $"This order is {order.Status} and can't be paid now."
                    : "This order is paid on delivery.");

            var amount = ToMinorUnits(order.GetTotal());
            var intent = await paymentGateway.CreateOrUpdatePaymentIntentAsync(order.PaymentIntentId, amount, new Dictionary<string, string>
            {
                ["orderId"] = order.Id.ToString(),
                ["buyerEmail"] = order.BuyerEmail,
            });

            if (order.PaymentIntentId != intent.PaymentIntentId)
            {
                order.PaymentIntentId = intent.PaymentIntentId;
                order.UpdatedAt = DateTimeOffset.UtcNow;
                await unitOfWork.SaveChangesAsync();
            }

            return new OrderPayment(order.Id, intent.PaymentIntentId, intent.ClientSecret, amount, paymentOptions.Value.Currency);
        }

        public async Task HandleWebhookAsync(string json, string signatureHeader)
        {
            var webhookEvent = paymentGateway.ParseWebhookEvent(json, signatureHeader);
            if (webhookEvent is null)
                return;

            var order = await Orders.GetEntityWithSpecAsync(new OrderByPaymentIntentSpecification(webhookEvent.PaymentIntentId));
            if (order is null)
            {
                logger.LogWarning("Payment webhook for unknown payment intent {PaymentIntentId}", webhookEvent.PaymentIntentId);
                return;
            }

            switch (webhookEvent.Type)
            {
                case PaymentWebhookEventType.PaymentSucceeded:
                    await HandlePaymentSucceededAsync(order, webhookEvent);
                    break;

                case PaymentWebhookEventType.PaymentFailed when order.Status == OrderStatus.Pending:
                    order.Status = OrderStatus.PaymentFailed;
                    order.UpdatedAt = DateTimeOffset.UtcNow;
                    await unitOfWork.SaveChangesAsync();
                    break;
            }
        }

        private async Task HandlePaymentSucceededAsync(Order order, PaymentWebhookEvent webhookEvent)
        {
            // Webhooks can arrive more than once; only the first one changes anything.
            if (order.PaidAt is not null)
                return;

            var expected = ToMinorUnits(order.GetTotal());
            if (webhookEvent.AmountReceived != expected)
            {
                logger.LogError("Order {OrderId} received {Received} but expected {Expected}; not marking it paid", order.Id, webhookEvent.AmountReceived, expected);
                return;
            }

            order.PaidAt = DateTimeOffset.UtcNow;
            order.UpdatedAt = order.PaidAt;

            if (order.Status == OrderStatus.Cancelled)
            {
                // Paid after it was cancelled (e.g. it expired while the customer was paying): give the money back.
                logger.LogWarning("Order {OrderId} was paid after it was cancelled; refunding", order.Id);
                await paymentGateway.RefundAsync(webhookEvent.PaymentIntentId);
            }
            else if (order.Status is OrderStatus.Pending or OrderStatus.PaymentFailed)
            {
                order.Status = OrderStatus.PaymentReceived;
            }

            await unitOfWork.SaveChangesAsync();
        }
    }
}
