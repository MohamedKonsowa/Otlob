namespace Otlob.Core.Entities
{
    public enum DiscountType
    {
        // Value is a percentage of the subtotal (0-100).
        Percentage,

        // Value is an amount taken off the subtotal.
        FixedAmount
    }

    public class Coupon : BaseEntity
    {
        // Stored upper-case; codes are matched case-insensitively.
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;

        public DiscountType DiscountType { get; set; }
        public decimal Value { get; set; }

        public decimal? MinimumSubtotal { get; set; }
        public DateTimeOffset? StartsAt { get; set; }
        public DateTimeOffset? ExpiresAt { get; set; }

        // Null means unlimited.
        public int? MaxUses { get; set; }
        public int TimesUsed { get; set; }

        public bool IsActive { get; set; } = true;

        public static string NormalizeCode(string code) => code.Trim().ToUpperInvariant();

        // Returns why the coupon can't be used for this subtotal, or null if it can.
        public string? GetValidationError(decimal subtotal, DateTimeOffset now)
        {
            if (!IsActive) return "This coupon is not active.";
            if (StartsAt is { } startsAt && now < startsAt) return "This coupon is not valid yet.";
            if (ExpiresAt is { } expiresAt && now >= expiresAt) return "This coupon has expired.";
            if (MaxUses is { } maxUses && TimesUsed >= maxUses) return "This coupon has been fully used.";
            if (MinimumSubtotal is { } minimum && subtotal < minimum) return $"This coupon needs a subtotal of at least {minimum:0.##}.";
            return null;
        }

        // The amount taken off, never more than the subtotal.
        public decimal CalculateDiscount(decimal subtotal)
        {
            var discount = DiscountType switch
            {
                DiscountType.Percentage => Math.Round(subtotal * Value / 100m, 2, MidpointRounding.AwayFromZero),
                DiscountType.FixedAmount => Value,
                _ => 0m,
            };

            return Math.Clamp(discount, 0m, subtotal);
        }
    }
}
