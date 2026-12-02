namespace Otlob.Service.Services
{
    public class ReviewService(IUnitOfWork unitOfWork, ICatalogCache catalogCache) : IReviewService
    {
        private static readonly OrderStatus[] PurchasedStatuses =
            [OrderStatus.PaymentReceived, OrderStatus.Confirmed, OrderStatus.Shipped, OrderStatus.Delivered];

        private IGenericRepository<ProductReview> Reviews => unitOfWork.Repository<ProductReview>();

        public async Task<(IReadOnlyList<ProductReview> Reviews, int Count)> GetReviewsAsync(int productId, int pageIndex, int pageSize)
        {
            await EnsureProductExistsAsync(productId);

            var paging = new PagingParams { PageIndex = pageIndex, PageSize = pageSize };
            var reviews = await Reviews.GetAllWithSpecAsync(new ProductReviewsSpecification(productId, paging.Skip, paging.PageSize));
            var count = await Reviews.CountAsync(new ProductReviewsCountSpecification(productId));
            return (reviews, count);
        }

        public async Task<ProductReview> UpsertReviewAsync(int productId, string userId, string buyerEmail, string displayName, int rating, string comment)
        {
            if (rating is < 1 or > 5)
                throw new BadRequestException("Rating must be between 1 and 5.");

            await EnsureProductExistsAsync(productId);

            var hasBought = await unitOfWork.Repository<Order>().GetAnyByPredicate(o =>
                o.BuyerEmail == buyerEmail &&
                PurchasedStatuses.Contains(o.Status) &&
                o.Items.Any(i => i.Product.ProductId == productId)) is not null;

            if (!hasBought)
                throw new BadRequestException("You can review a product after you've bought it.");

            var review = await Reviews.GetAnyByPredicate(r => r.ProductId == productId && r.UserId == userId);
            if (review is null)
            {
                review = new ProductReview { ProductId = productId, UserId = userId };
                await Reviews.Add(review);
            }
            else
            {
                review.UpdatedAt = DateTimeOffset.UtcNow;
            }

            review.DisplayName = displayName;
            review.Rating = rating;
            review.Comment = comment.Trim();

            await unitOfWork.SaveChangesAsync();
            await RecalculateRatingAsync(productId);
            return review;
        }

        public async Task DeleteReviewAsync(int productId, string userId)
        {
            var review = await Reviews.GetAnyByPredicate(r => r.ProductId == productId && r.UserId == userId)
                ?? throw new NotFoundException("You haven't reviewed this product.");

            await DeleteAsync(review);
        }

        public async Task DeleteReviewByIdAsync(int productId, int reviewId)
        {
            var review = await Reviews.GetAnyByPredicate(r => r.ProductId == productId && r.Id == reviewId)
                ?? throw new NotFoundException($"Review {reviewId} was not found.");

            await DeleteAsync(review);
        }

        private async Task DeleteAsync(ProductReview review)
        {
            Reviews.Delete(review);
            await unitOfWork.SaveChangesAsync();
            await RecalculateRatingAsync(review.ProductId);
        }

        private async Task EnsureProductExistsAsync(int productId)
        {
            if (await unitOfWork.Repository<Product>().GetById(productId) is null)
                throw new NotFoundException($"Product {productId} was not found.");
        }

        // Stores the average and count on the product so the catalog can show and sort by them cheaply.
        private async Task RecalculateRatingAsync(int productId)
        {
            var product = await unitOfWork.Repository<Product>().GetById(productId);
            if (product is null) return;

            var ratings = (await Reviews.GetAllWithSpecAsync(new ProductReviewsCountSpecification(productId)))
                          .Select(r => r.Rating)
                          .ToList();

            product.ReviewCount = ratings.Count;
            product.AverageRating = ratings.Count == 0 ? 0 : Math.Round(ratings.Average(), 2);
            await unitOfWork.SaveChangesAsync();
            await catalogCache.InvalidateAsync();
        }
    }
}
