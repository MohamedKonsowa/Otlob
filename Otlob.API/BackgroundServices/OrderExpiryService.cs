namespace Otlob.API.BackgroundServices
{
    // Card orders hold stock while they wait for payment. Orders that stay unpaid too long are cancelled,
    // which puts their stock back and stops the payment from going through later.
    public class OrderExpiryService(
        IServiceScopeFactory scopeFactory,
        IOptions<PaymentOptions> paymentOptions,
        ILogger<OrderExpiryService> logger) : BackgroundService
    {
        private static readonly TimeSpan Interval = TimeSpan.FromMinutes(5);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(Interval);
            do
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var orders = scope.ServiceProvider.GetRequiredService<IOrderService>();
                    var timeout = TimeSpan.FromMinutes(paymentOptions.Value.UnpaidOrderTimeoutMinutes);
                    var cancelled = await orders.CancelUnpaidCardOrdersPlacedBeforeAsync(DateTimeOffset.UtcNow - timeout);
                    if (cancelled > 0)
                        logger.LogInformation("Cancelled {Count} card orders unpaid for over {Minutes} minutes", cancelled, timeout.TotalMinutes);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Order expiry check failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
