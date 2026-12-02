namespace Otlob.Core.Entities.Orders
{
    public class OrderItem : BaseEntity
    {
        public ProductItemOrdered Product { get; set; } = new();
        public decimal Price { get; set; }
        public int Quantity { get; set; }
    }

    // A snapshot of the product when it was ordered, so later catalog changes don't rewrite order history.
    public class ProductItemOrdered
    {
        public int ProductId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string PictureUrl { get; set; } = string.Empty;
    }
}
