namespace Otlob.Repository.Repositories
{
    public class CouponRepository(AppDbContext appDbContext) : ICouponRepository
    {
        public async Task<Coupon?> GetByCodeAsync(string code)
        {
            var normalized = Coupon.NormalizeCode(code);
            return await appDbContext.Coupons.AsNoTracking().FirstOrDefaultAsync(c => c.Code == normalized);
        }

        public async Task<bool> TryUseAsync(int couponId)
            => await appDbContext.Coupons
                                 .Where(c => c.Id == couponId && (c.MaxUses == null || c.TimesUsed < c.MaxUses))
                                 .ExecuteUpdateAsync(set => set.SetProperty(c => c.TimesUsed, c => c.TimesUsed + 1)) == 1;

        public async Task ReleaseUseAsync(string code)
        {
            var normalized = Coupon.NormalizeCode(code);
            await appDbContext.Coupons
                              .Where(c => c.Code == normalized && c.TimesUsed > 0)
                              .ExecuteUpdateAsync(set => set.SetProperty(c => c.TimesUsed, c => c.TimesUsed - 1));
        }
    }
}
