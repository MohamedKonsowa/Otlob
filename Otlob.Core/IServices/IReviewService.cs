namespace Otlob.Core.IServices
{
    public interface IReviewService
    {
        Task<(IReadOnlyList<ProductReview> Reviews, int Count)> GetReviewsAsync(int productId, int pageIndex, int pageSize);

        // Creates the user's review of the product, or updates it if they already wrote one.
        // Only users with a paid, confirmed, shipped or delivered order containing the product may review it.
        Task<ProductReview> UpsertReviewAsync(int productId, string userId, string buyerEmail, string displayName, int rating, string comment);

        Task DeleteReviewAsync(int productId, string userId);

        // Admin moderation.
        Task DeleteReviewByIdAsync(int productId, int reviewId);
    }
}
