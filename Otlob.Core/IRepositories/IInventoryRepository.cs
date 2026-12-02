namespace Otlob.Core.IRepositories
{
    // Stock changes run as single conditional UPDATE statements, so two buyers can't both take the last unit.
    public interface IInventoryRepository
    {
        // Takes the quantity out of stock if enough is left. Returns false (and changes nothing) otherwise.
        Task<bool> TryReserveStockAsync(int productId, int quantity);

        // Puts the quantity back, e.g. when an order is cancelled. Does nothing if the product was deleted.
        Task ReleaseStockAsync(int productId, int quantity);
    }
}
