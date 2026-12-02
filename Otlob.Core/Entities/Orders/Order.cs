namespace Otlob.Core.Entities.Orders
{
    public class Order : BaseEntity
    {
        public string BuyerEmail { get; set; } = string.Empty;

        // The buyer's user id (null for orders placed before it was recorded).
        public string? BuyerUserId { get; set; }
        public DateTimeOffset OrderDate { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? UpdatedAt { get; set; }
        public OrderStatus Status { get; set; } = OrderStatus.Pending;
        public OrderAddress ShippingAddress { get; set; } = new();

        public int DeliveryMethodId { get; set; }
        public DeliveryMethod DeliveryMethod { get; set; } = null!;

        // Copied from the delivery method when the order is placed, so later price changes don't alter the order.
        public decimal ShippingPrice { get; set; }

        public List<OrderItem> Items { get; set; } = [];

        // Sum of the item lines, before discount and delivery.
        public decimal Subtotal { get; set; }

        public string? CouponCode { get; set; }
        public decimal Discount { get; set; }

        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.CashOnDelivery;
        public string? PaymentIntentId { get; set; }
        public DateTimeOffset? PaidAt { get; set; }

        public decimal GetTotal() => Subtotal - Discount + ShippingPrice;
    }
}
