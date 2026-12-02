using Otlob.Core.Entities;
using Otlob.Core.Entities.Orders;

namespace Otlob.Tests.Unit
{
    public class CouponRuleTests
    {
        private static readonly DateTimeOffset Now = new(2026, 6, 1, 12, 0, 0, TimeSpan.Zero);

        [Theory]
        [InlineData(DiscountType.Percentage, 10, 199.99, 20.00)]
        [InlineData(DiscountType.Percentage, 100, 50, 50)]
        [InlineData(DiscountType.FixedAmount, 30, 100, 30)]
        [InlineData(DiscountType.FixedAmount, 500, 100, 100)]
        public void Discount_is_calculated_and_capped_at_the_subtotal(DiscountType type, decimal value, decimal subtotal, decimal expected)
        {
            var coupon = new Coupon { DiscountType = type, Value = value };
            Assert.Equal(expected, coupon.CalculateDiscount(subtotal));
        }

        [Fact]
        public void Validation_checks_every_rule()
        {
            Assert.Null(new Coupon().GetValidationError(100, Now));
            Assert.Contains("not active", new Coupon { IsActive = false }.GetValidationError(100, Now));
            Assert.Contains("not valid yet", new Coupon { StartsAt = Now.AddDays(1) }.GetValidationError(100, Now));
            Assert.Contains("expired", new Coupon { ExpiresAt = Now }.GetValidationError(100, Now));
            Assert.Contains("fully used", new Coupon { MaxUses = 2, TimesUsed = 2 }.GetValidationError(100, Now));
            Assert.Contains("at least 150", new Coupon { MinimumSubtotal = 150 }.GetValidationError(100, Now));
        }

        [Fact]
        public void Codes_are_normalized()
            => Assert.Equal("SUMMER-25", Coupon.NormalizeCode("  summer-25 "));
    }

    public class OrderStatusRuleTests
    {
        private static Order Order(OrderStatus status, PaymentMethod method = PaymentMethod.CashOnDelivery)
            => new() { Status = status, PaymentMethod = method };

        [Theory]
        [InlineData(OrderStatus.Pending, OrderStatus.Confirmed, true)]
        [InlineData(OrderStatus.Confirmed, OrderStatus.Shipped, true)]
        [InlineData(OrderStatus.Shipped, OrderStatus.Delivered, true)]
        [InlineData(OrderStatus.Pending, OrderStatus.Shipped, false)]
        [InlineData(OrderStatus.Shipped, OrderStatus.Cancelled, false)]
        [InlineData(OrderStatus.Delivered, OrderStatus.Cancelled, false)]
        [InlineData(OrderStatus.Pending, OrderStatus.PaymentReceived, false)]
        [InlineData(OrderStatus.Confirmed, OrderStatus.Cancelled, true)]
        public void Admin_transitions_for_cash_orders(OrderStatus from, OrderStatus to, bool allowed)
            => Assert.Equal(allowed, OrderStatusRules.CanAdminChange(Order(from), to));

        [Fact]
        public void Card_orders_are_confirmed_by_payment_not_by_hand()
        {
            Assert.False(OrderStatusRules.CanAdminChange(Order(OrderStatus.Pending, PaymentMethod.Card), OrderStatus.Confirmed));
            Assert.True(OrderStatusRules.CanAdminChange(Order(OrderStatus.PaymentReceived, PaymentMethod.Card), OrderStatus.Confirmed));
            Assert.True(OrderStatusRules.CanAdminChange(Order(OrderStatus.PaymentReceived, PaymentMethod.Card), OrderStatus.Shipped));
        }

        [Fact]
        public void Customers_can_only_cancel_unpaid_orders()
        {
            Assert.True(OrderStatusRules.CanBeCancelledByCustomer(OrderStatus.Pending));
            Assert.True(OrderStatusRules.CanBeCancelledByCustomer(OrderStatus.PaymentFailed));
            Assert.False(OrderStatusRules.CanBeCancelledByCustomer(OrderStatus.PaymentReceived));
            Assert.False(OrderStatusRules.CanBeCancelledByCustomer(OrderStatus.Confirmed));
        }

        [Fact]
        public void Total_subtracts_discount_and_adds_shipping()
            => Assert.Equal(950m, new Order { Subtotal = 1000m, Discount = 100m, ShippingPrice = 50m }.GetTotal());
    }
}
