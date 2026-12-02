namespace Otlob.API.Controllers.Dtos.CommerceDtos
{
    // GET /api/payments/config
    public class PaymentConfigDto
    {
        public bool CardPaymentsEnabled { get; set; }
        public string? PublishableKey { get; set; }
        public string Currency { get; set; } = string.Empty;
    }

    // POST /api/payments/{orderId}: what Stripe.js needs to collect the payment.
    public class OrderPaymentDto
    {
        public int OrderId { get; set; }
        public string PaymentIntentId { get; set; } = string.Empty;
        public string ClientSecret { get; set; } = string.Empty;
        public decimal Amount { get; set; }
        public string Currency { get; set; } = string.Empty;
    }

    public class CouponDto
    {
        public int Id { get; set; }
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public DiscountType DiscountType { get; set; }
        public decimal Value { get; set; }
        public decimal? MinimumSubtotal { get; set; }
        public DateTimeOffset? StartsAt { get; set; }
        public DateTimeOffset? ExpiresAt { get; set; }
        public int? MaxUses { get; set; }
        public int TimesUsed { get; set; }
        public bool IsActive { get; set; }
    }

    public class CouponUpsertDto : IValidatableObject
    {
        [Required, RegularExpression("^[A-Za-z0-9_-]{3,50}$", ErrorMessage = "Use 3-50 letters, digits, '-' or '_'.")]
        public string Code { get; set; } = string.Empty;

        [StringLength(200)]
        public string Description { get; set; } = string.Empty;

        [Required]
        public DiscountType? DiscountType { get; set; }

        [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
        public decimal Value { get; set; }

        [Range(typeof(decimal), "0", "1000000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
        public decimal? MinimumSubtotal { get; set; }

        public DateTimeOffset? StartsAt { get; set; }
        public DateTimeOffset? ExpiresAt { get; set; }

        [Range(1, int.MaxValue)]
        public int? MaxUses { get; set; }

        public bool IsActive { get; set; } = true;

        public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
        {
            if (DiscountType == Core.Entities.DiscountType.Percentage && Value > 100)
                yield return new ValidationResult("A percentage discount can't be more than 100.", [nameof(Value)]);

            if (StartsAt is not null && ExpiresAt is not null && ExpiresAt <= StartsAt)
                yield return new ValidationResult("The expiry date must be after the start date.", [nameof(ExpiresAt)]);
        }
    }

    // POST /api/coupons/quote: preview a coupon against a basket before ordering.
    public class CouponQuoteRequestDto
    {
        [Required, StringLength(50)]
        public string Code { get; set; } = string.Empty;

        [Required, StringLength(64)]
        public string BasketId { get; set; } = string.Empty;
    }

    public class CouponQuoteDto
    {
        public string Code { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Subtotal { get; set; }
        public decimal Discount { get; set; }
        public decimal SubtotalAfterDiscount { get; set; }
    }
}
