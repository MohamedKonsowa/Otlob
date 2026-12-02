namespace Otlob.Core.Entities
{
    public class ProductImage : BaseEntity
    {
        public int ProductId { get; set; }

        // A path relative to the API (e.g. "uploads/products/x.webp") or an absolute URL.
        public string Url { get; set; } = string.Empty;

        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
    }
}
