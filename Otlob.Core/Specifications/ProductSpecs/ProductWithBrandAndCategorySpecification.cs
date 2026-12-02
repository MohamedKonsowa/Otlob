namespace Otlob.Core.Specifications.ProductSpecs
{
    public class ProductWithBrandAndCategorySpecification : BaseSpecification<Product>
    {
        // A filtered, sorted page of products.
        public ProductWithBrandAndCategorySpecification(ProductSpecParams specParams)
            : base(ProductFilter.For(specParams))
        {
            AddInclude(p => p.Brand);
            AddInclude(p => p.Category);

            switch (specParams.Sort?.ToLowerInvariant())
            {
                case "priceasc":
                    AddOrderBy(p => p.Price);
                    break;
                case "pricedesc":
                    AddOrderByDescending(p => p.Price);
                    break;
                case "rating":
                    AddOrderByDescending(p => p.AverageRating);
                    break;
                case "newest":
                    AddOrderByDescending(p => p.CreatedAt);
                    break;
                case "bestselling":
                    AddOrderByDescending(p => p.SoldQuantity);
                    break;
                default:
                    AddOrderBy(p => p.Name);
                    break;
            }

            ApplyPaging(specParams.Skip, specParams.PageSize);
        }

        // A single product by id, with its extra images.
        public ProductWithBrandAndCategorySpecification(int id)
            : base(p => p.Id == id)
        {
            AddInclude(p => p.Brand);
            AddInclude(p => p.Category);
            AddInclude(p => p.Images);
        }
    }

    // Several products by id, e.g. everything in a basket.
    public class ProductsByIdsSpecification : BaseSpecification<Product>
    {
        public ProductsByIdsSpecification(IReadOnlyCollection<int> ids)
            : base(p => ids.Contains(p.Id))
        {
            AddInclude(p => p.Brand);
            AddInclude(p => p.Category);
        }
    }

    // Same filter as the paged query, without paging, so the total count matches the page.
    public class ProductWithFilterForCountSpecification(ProductSpecParams specParams)
        : BaseSpecification<Product>(ProductFilter.For(specParams))
    {
    }

    internal static class ProductFilter
    {
        public static Expression<Func<Product, bool>> For(ProductSpecParams specParams)
        {
            var search = specParams.Search;
            var brandId = specParams.BrandId;
            var categoryId = specParams.CategoryId;
            var minPrice = specParams.MinPrice;
            var maxPrice = specParams.MaxPrice;
            var inStockOnly = specParams.InStock == true;

            return p =>
                (search == null || p.Name.Contains(search) || p.Description.Contains(search)) &&
                (!brandId.HasValue || p.BrandId == brandId) &&
                (!categoryId.HasValue || p.CategoryId == categoryId) &&
                (!minPrice.HasValue || p.Price >= minPrice) &&
                (!maxPrice.HasValue || p.Price <= maxPrice) &&
                (!inStockOnly || p.StockQuantity > 0);
        }
    }
}
