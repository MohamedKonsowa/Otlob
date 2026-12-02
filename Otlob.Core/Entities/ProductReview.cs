namespace Otlob.Core.Entities
{
    // One review per user per product. Only users who bought the product can write one.
    public class ProductReview : BaseEntity
    {
        public int ProductId { get; set; }

        public string UserId { get; set; } = string.Empty;

        // Copied from the user when the review is saved.
        public string DisplayName { get; set; } = string.Empty;

        public int Rating { get; set; }
        public string Comment { get; set; } = string.Empty;

        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;
        public DateTimeOffset? UpdatedAt { get; set; }
    }
}
