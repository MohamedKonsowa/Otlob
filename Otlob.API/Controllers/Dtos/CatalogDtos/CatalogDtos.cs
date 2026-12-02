namespace Otlob.API.Controllers.Dtos.CatalogDtos
{
    public class ProductDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public string ImageUrl { get; set; } = string.Empty;
        public int BrandId { get; set; }
        public string Brand { get; set; } = string.Empty;
        public int CategoryId { get; set; }
        public string Category { get; set; } = string.Empty;
        public int StockQuantity { get; set; }
        public bool InStock => StockQuantity > 0;
        public double AverageRating { get; set; }
        public int ReviewCount { get; set; }
        public DateTimeOffset CreatedAt { get; set; }

        // Updated in the background by entity update requests, so they can lag a few seconds behind new orders.
        public int SoldQuantity { get; set; }
        public DateTimeOffset? LastOrderedAt { get; set; }

        // Extra pictures. Only filled in by GET /api/products/{id}.
        public List<ProductImageDto> Images { get; set; } = [];
    }

    public class ProductImageDto
    {
        public int Id { get; set; }
        public string Url { get; set; } = string.Empty;
        public bool IsMain { get; set; }
    }

    // Body for creating or updating a product (admin only).
    public class ProductUpsertDto
    {
        [Required, StringLength(200)]
        public string Name { get; set; } = string.Empty;

        [Required, StringLength(2000)]
        public string Description { get; set; } = string.Empty;

        [Range(typeof(decimal), "0.01", "1000000", ParseLimitsInInvariantCulture = true, ConvertValueInInvariantCulture = true)]
        public decimal Price { get; set; }

        // A path relative to the API (e.g. "images/products/x.png") or an absolute URL.
        // Uploading an image with setAsMain=true replaces it.
        [Required, StringLength(500)]
        public string ImageUrl { get; set; } = string.Empty;

        [Range(1, int.MaxValue)]
        public int BrandId { get; set; }

        [Range(1, int.MaxValue)]
        public int CategoryId { get; set; }

        [Range(0, 1_000_000)]
        public int StockQuantity { get; set; }
    }

    // Brands and categories share this shape.
    public class NamedItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class NamedItemUpsertDto
    {
        [Required, StringLength(100, MinimumLength = 1)]
        public string Name { get; set; } = string.Empty;
    }

    public class ReviewDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string DisplayName { get; set; } = string.Empty;
        public int Rating { get; set; }
        public string Comment { get; set; } = string.Empty;
        public DateTimeOffset CreatedAt { get; set; }
        public DateTimeOffset? UpdatedAt { get; set; }

        // True when the signed-in user wrote this review.
        public bool IsMine { get; set; }
    }

    public class ReviewUpsertDto
    {
        [Range(1, 5)]
        public int Rating { get; set; }

        [StringLength(2000)]
        public string Comment { get; set; } = string.Empty;
    }
}
