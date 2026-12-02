namespace Otlob.Core.Specifications.ProductSpecs
{
    // Query-string parameters for GET /api/products.
    public class ProductSpecParams : PagingParams
    {
        public int? BrandId { get; set; }
        public int? CategoryId { get; set; }

        public decimal? MinPrice { get; set; }
        public decimal? MaxPrice { get; set; }

        // true: only products with stock left.
        public bool? InStock { get; set; }

        // "name" (default), "priceAsc", "priceDesc", "rating", "newest" or "bestSelling".
        public string? Sort { get; set; }

        private string? _search;

        // Matches the product name or description.
        public string? Search
        {
            get => _search;
            set => _search = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }
}
