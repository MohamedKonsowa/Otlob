namespace Otlob.API.BackgroundServices
{
    // Baskets live in SQL Server instead of a cache with a TTL, so stale ones are removed here once a day.
    public class BasketCleanupService(IServiceScopeFactory scopeFactory, ILogger<BasketCleanupService> logger) : BackgroundService
    {
        private static readonly TimeSpan MaxBasketAge = TimeSpan.FromDays(30);
        private static readonly TimeSpan Interval = TimeSpan.FromDays(1);

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(Interval);
            do
            {
                try
                {
                    await using var scope = scopeFactory.CreateAsyncScope();
                    var baskets = scope.ServiceProvider.GetRequiredService<IBasketRepository>();
                    var removed = await baskets.DeleteBasketsNotUpdatedSinceAsync(DateTimeOffset.UtcNow - MaxBasketAge);
                    if (removed > 0)
                        logger.LogInformation("Removed {Count} baskets not updated in {Days} days", removed, MaxBasketAge.TotalDays);
                }
                catch (Exception ex) when (!stoppingToken.IsCancellationRequested)
                {
                    logger.LogError(ex, "Basket cleanup failed");
                }
            }
            while (await timer.WaitForNextTickAsync(stoppingToken));
        }
    }
}
