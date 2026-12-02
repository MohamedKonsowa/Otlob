namespace Otlob.Repository.Repositories
{
    public class BasketRepository(AppDbContext appDbContext) : IBasketRepository
    {
        public async Task<CustomerBasket?> GetBasketAsync(string basketId)
            => await appDbContext.CustomerBaskets
                                 .AsNoTracking()
                                 .Include(b => b.Items)
                                 .FirstOrDefaultAsync(b => b.Id == basketId);

        public async Task<CustomerBasket?> GetBasketByUserIdAsync(string userId)
            => await appDbContext.CustomerBaskets
                                 .AsNoTracking()
                                 .Include(b => b.Items)
                                 .OrderByDescending(b => b.UpdatedAt)
                                 .FirstOrDefaultAsync(b => b.UserId == userId);

        public async Task<CustomerBasket> UpdateBasketAsync(CustomerBasket basket)
        {
            var existing = await appDbContext.CustomerBaskets
                                             .Include(b => b.Items)
                                             .FirstOrDefaultAsync(b => b.Id == basket.Id);

            var items = basket.Items.Select(i => new BasketItem
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                PictureUrl = i.PictureUrl,
                Brand = i.Brand,
                Category = i.Category,
                Price = i.Price,
                Quantity = i.Quantity,
            }).ToList();

            if (existing is null)
            {
                existing = new CustomerBasket { Id = basket.Id };
                appDbContext.CustomerBaskets.Add(existing);
            }
            else
            {
                // Replace the item list; EF deletes the removed rows because the items can't exist without a basket.
                existing.Items.Clear();
            }

            if (basket.UserId is not null)
                existing.UserId = basket.UserId;

            existing.Items.AddRange(items);
            existing.UpdatedAt = DateTimeOffset.UtcNow;

            await appDbContext.SaveChangesAsync();
            return existing;
        }

        public async Task<bool> DeleteBasketAsync(string basketId)
            => await appDbContext.CustomerBaskets
                                 .Where(b => b.Id == basketId)
                                 .ExecuteDeleteAsync() > 0;

        public async Task<int> DeleteBasketsNotUpdatedSinceAsync(DateTimeOffset cutoff)
            => await appDbContext.CustomerBaskets
                                 .Where(b => b.UpdatedAt < cutoff)
                                 .ExecuteDeleteAsync();
    }
}
