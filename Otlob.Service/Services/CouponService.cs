namespace Otlob.Service.Services
{
    public class CouponService(ICouponRepository couponRepository) : ICouponService
    {
        public async Task<CouponQuote> QuoteAsync(string code, decimal subtotal)
        {
            var coupon = await couponRepository.GetByCodeAsync(code)
                ?? throw new BadRequestException($"Coupon '{Coupon.NormalizeCode(code)}' does not exist.");

            var error = coupon.GetValidationError(subtotal, DateTimeOffset.UtcNow);
            if (error is not null)
                throw new BadRequestException(error);

            return new CouponQuote(coupon, subtotal, coupon.CalculateDiscount(subtotal));
        }
    }
}
