namespace Otlob.API.Controllers
{
    [Authorize]
    public class WishlistController(IUnitOfWork unitOfWork) : BaseApiController
    {
        private IGenericRepository<WishlistItem> Wishlist => unitOfWork.Repository<WishlistItem>();

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<ProductDto>>> GetWishlist()
        {
            var items = await Wishlist.GetAllWithSpecAsync(new WishlistSpecification(CurrentUserId!));
            return Ok(items.Select(i => i.Product.ToDto(BaseUrl)).ToList());
        }

        // Adding a product that's already on the list does nothing.
        [HttpPut("{productId:int}")]
        public async Task<IActionResult> AddToWishlist(int productId)
        {
            if (await unitOfWork.Repository<Product>().GetById(productId) is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Product {productId} was not found.");

            var userId = CurrentUserId!;
            if (await Wishlist.GetAnyByPredicate(w => w.UserId == userId && w.ProductId == productId) is null)
            {
                await Wishlist.Add(new WishlistItem { UserId = userId, ProductId = productId });
                try
                {
                    await unitOfWork.SaveChangesAsync();
                }
                catch (DbUpdateException)
                {
                    // Added by a concurrent request; the unique index kept a single row.
                }
            }

            return NoContent();
        }

        [HttpDelete("{productId:int}")]
        public async Task<IActionResult> RemoveFromWishlist(int productId)
        {
            var userId = CurrentUserId!;
            var item = await Wishlist.GetAnyByPredicate(w => w.UserId == userId && w.ProductId == productId);
            if (item is not null)
            {
                Wishlist.Delete(item);
                await unitOfWork.SaveChangesAsync();
            }

            return NoContent();
        }
    }
}
