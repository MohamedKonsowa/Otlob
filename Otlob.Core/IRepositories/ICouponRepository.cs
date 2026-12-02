namespace Otlob.Core.IRepositories
{
    public interface ICouponRepository
    {
        Task<Coupon?> GetByCodeAsync(string code);

        // Counts one use if the coupon still has uses left. Returns false (and changes nothing) otherwise.
        Task<bool> TryUseAsync(int couponId);

        // Gives one use back, e.g. when an order is cancelled.
        Task ReleaseUseAsync(string code);
    }
}
