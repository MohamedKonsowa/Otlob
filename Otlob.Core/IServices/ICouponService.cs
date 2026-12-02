namespace Otlob.Core.IServices
{
    public interface ICouponService
    {
        // Looks up the code and checks it can be used for this subtotal. Throws BadRequestException if not.
        Task<CouponQuote> QuoteAsync(string code, decimal subtotal);
    }

    public record CouponQuote(Coupon Coupon, decimal Subtotal, decimal Discount);
}
