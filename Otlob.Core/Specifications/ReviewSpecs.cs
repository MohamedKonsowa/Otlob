namespace Otlob.Core.Specifications
{
    // A page of a product's reviews, newest first.
    public class ProductReviewsSpecification : BaseSpecification<ProductReview>
    {
        public ProductReviewsSpecification(int productId, int skip, int take)
            : base(r => r.ProductId == productId)
        {
            AddOrderByDescending(r => r.CreatedAt);
            ApplyPaging(skip, take);
        }
    }

    public class ProductReviewsCountSpecification(int productId)
        : BaseSpecification<ProductReview>(r => r.ProductId == productId);

    // The signed-in user's wishlist, newest first, with product details.
    public class WishlistSpecification : BaseSpecification<WishlistItem>
    {
        public WishlistSpecification(string userId)
            : base(w => w.UserId == userId)
        {
            AddInclude("Product.Brand");
            AddInclude("Product.Category");
            AddOrderByDescending(w => w.AddedAt);
        }
    }
}
