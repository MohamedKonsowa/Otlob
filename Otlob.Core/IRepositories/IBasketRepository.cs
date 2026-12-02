namespace Otlob.Core.IRepositories
{
    public interface IBasketRepository
    {
        Task<CustomerBasket?> GetBasketAsync(string basketId);

        // The basket a signed-in user has claimed, if any.
        Task<CustomerBasket?> GetBasketByUserIdAsync(string userId);

        // Creates the basket or replaces its items (and owner, when basket.UserId is set). Returns the saved basket.
        Task<CustomerBasket> UpdateBasketAsync(CustomerBasket basket);

        Task<bool> DeleteBasketAsync(string basketId);

        // Removes baskets that haven't been touched since the cutoff. Returns how many were removed.
        Task<int> DeleteBasketsNotUpdatedSinceAsync(DateTimeOffset cutoff);
    }
}
