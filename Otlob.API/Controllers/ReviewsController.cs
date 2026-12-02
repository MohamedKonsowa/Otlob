namespace Otlob.API.Controllers
{
    [Route("api/products/{productId:int}/reviews")]
    public class ReviewsController(IReviewService reviewService) : BaseApiController
    {
        // Not output-cached: each review says whether the signed-in user wrote it.
        [HttpGet]
        public async Task<ActionResult<Pagination<ReviewDto>>> GetReviews(int productId, [FromQuery] PagingParams paging)
        {
            var (reviews, count) = await reviewService.GetReviewsAsync(productId, paging.PageIndex, paging.PageSize);
            var data = reviews.Select(r => r.ToDto(CurrentUserId)).ToList();
            return Ok(new Pagination<ReviewDto>(paging.PageIndex, paging.PageSize, count, data));
        }

        // Creates or updates the signed-in user's review.
        [Authorize]
        [HttpPost]
        public async Task<ActionResult<ReviewDto>> UpsertReview(int productId, ReviewUpsertDto dto)
        {
            var review = await reviewService.UpsertReviewAsync(productId, CurrentUserId!, CurrentUserEmail, CurrentUserDisplayName, dto.Rating, dto.Comment);
            return Ok(review.ToDto(CurrentUserId));
        }

        [Authorize]
        [HttpDelete("mine")]
        public async Task<IActionResult> DeleteMyReview(int productId)
        {
            await reviewService.DeleteReviewAsync(productId, CurrentUserId!);
            return NoContent();
        }

        [Authorize(Roles = Roles.Admin)]
        [HttpDelete("{reviewId:int}")]
        public async Task<IActionResult> DeleteReview(int productId, int reviewId)
        {
            await reviewService.DeleteReviewByIdAsync(productId, reviewId);
            return NoContent();
        }
    }
}
