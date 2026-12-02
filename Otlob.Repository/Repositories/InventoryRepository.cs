namespace Otlob.Repository.Repositories
{
    public class InventoryRepository(AppDbContext appDbContext) : IInventoryRepository
    {
        // UPDATE Products SET StockQuantity = StockQuantity - @quantity WHERE Id = @id AND StockQuantity >= @quantity
        public async Task<bool> TryReserveStockAsync(int productId, int quantity)
            => await appDbContext.Products
                                 .Where(p => p.Id == productId && p.StockQuantity >= quantity)
                                 .ExecuteUpdateAsync(set => set.SetProperty(p => p.StockQuantity, p => p.StockQuantity - quantity)) == 1;

        public async Task ReleaseStockAsync(int productId, int quantity)
            => await appDbContext.Products
                                 .Where(p => p.Id == productId)
                                 .ExecuteUpdateAsync(set => set.SetProperty(p => p.StockQuantity, p => p.StockQuantity + quantity));
    }
}
