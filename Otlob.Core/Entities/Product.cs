namespace Otlob.Core.Entities
{
    public class Product : BaseEntity
    {
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Price { get; set; }

        // The main picture. Extra pictures are in Images.
        public string ImageUrl { get; set; } = string.Empty;

        public int StockQuantity { get; set; }
        public DateTimeOffset CreatedAt { get; set; } = DateTimeOffset.UtcNow;

        // Kept in sync by the review service so the catalog can sort by rating without aggregating reviews.
        public double AverageRating { get; set; }
        public int ReviewCount { get; set; }

        // Cached columns kept up to date by entity update requests queued when orders are placed or cancelled.
        public int SoldQuantity { get; set; }
        public DateTimeOffset? LastOrderedAt { get; set; }

        public int CategoryId { get; set; }
        public Category Category { get; set; } = null!;

        public int BrandId { get; set; }
        public Brand Brand { get; set; } = null!;

        public List<ProductImage> Images { get; set; } = [];
    }
}
