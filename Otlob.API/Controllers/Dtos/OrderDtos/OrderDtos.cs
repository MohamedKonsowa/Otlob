namespace Otlob.API.Controllers.Dtos.OrderDtos
{
    public class CreateOrderDto
    {
        [Required, StringLength(64, MinimumLength = 1)]
        public string BasketId { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int DeliveryMethodId { get; set; }

        [Required]
        public AddressDto ShipToAddress { get; set; } = new();

        // CashOnDelivery (default) or Card. Card orders are paid with POST /api/payments/{orderId}.
        public PaymentMethod PaymentMethod { get; set; } = PaymentMethod.CashOnDelivery;

        [StringLength(50)]
        public string? CouponCode { get; set; }
    }

    public class OrderDto
    {
        public int Id { get; set; }
        public string BuyerEmail { get; set; } = string.Empty;
        public DateTimeOffset OrderDate { get; set; }
        public DateTimeOffset? UpdatedAt { get; set; }
        public OrderStatus Status { get; set; }
        public AddressDto ShipToAddress { get; set; } = new();
        public int DeliveryMethodId { get; set; }
        public string DeliveryMethod { get; set; } = string.Empty;
        public decimal ShippingPrice { get; set; }
        public List<OrderItemDto> Items { get; set; } = [];
        public decimal Subtotal { get; set; }
        public string? CouponCode { get; set; }
        public decimal Discount { get; set; }
        public decimal Total { get; set; }
        public PaymentMethod PaymentMethod { get; set; }
        public DateTimeOffset? PaidAt { get; set; }

        // What the current viewer may do next.
        public bool CanCancel { get; set; }
        public bool AwaitingPayment { get; set; }
    }

    public class OrderItemDto
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string PictureUrl { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public int Quantity { get; set; }
    }

    public class DeliveryMethodDto
    {
        public int Id { get; set; }
        public string ShortName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string DeliveryTime { get; set; } = string.Empty;
        public decimal Cost { get; set; }
    }

    public class UpdateOrderStatusDto
    {
        [Required]
        public OrderStatus? Status { get; set; }
    }
}
