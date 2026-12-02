namespace Otlob.API.Controllers
{
    // Baskets are keyed by a client-generated id and work without signing in.
    // A signed-in user who saves or merges a basket claims it; after that only they can read or change it.
    public class BasketController(IBasketRepository basketRepository, IUnitOfWork unitOfWork) : BaseApiController
    {
        private const int MaxQuantityPerLine = 100;

        // Returns an empty basket when the id is unknown, so clients can always render one.
        // Names and prices are refreshed from the catalog; items whose product was deleted are left out.
        [HttpGet("{id}")]
        public async Task<ActionResult<CustomerBasketDto>> GetBasket([StringLength(64)] string id)
        {
            var basket = await basketRepository.GetBasketAsync(id);
            if (basket is not null && !CanAccess(basket))
                return BasketNotFound(id);

            return Ok(await ToCurrentDtoAsync(basket ?? new CustomerBasket { Id = id }));
        }

        // Creates or replaces the basket. Product details and prices are taken from the catalog, not the request.
        [HttpPost]
        public async Task<ActionResult<CustomerBasketDto>> UpdateBasket(CustomerBasketDto basketDto)
        {
            var existing = await basketRepository.GetBasketAsync(basketDto.Id);
            if (existing is not null && !CanAccess(existing))
                return BasketNotFound(basketDto.Id);

            var requested = basketDto.Items
                                     .GroupBy(i => i.ProductId)
                                     .Select(g => (ProductId: g.Key, Quantity: g.Sum(i => i.Quantity)))
                                     .ToList();

            var products = await LoadProductsAsync(requested.Select(r => r.ProductId));
            var basket = new CustomerBasket { Id = basketDto.Id, UserId = CurrentUserId };
            foreach (var (productId, quantity) in requested)
            {
                if (!products.TryGetValue(productId, out var product))
                {
                    ModelState.AddModelError(nameof(basketDto.Items), $"Product {productId} does not exist.");
                    continue;
                }

                if (quantity > MaxQuantityPerLine)
                    ModelState.AddModelError(nameof(basketDto.Items), $"You can order at most {MaxQuantityPerLine} of '{product.Name}'.");
                else if (quantity > product.StockQuantity)
                    ModelState.AddModelError(nameof(basketDto.Items), product.StockQuantity == 0
                        ? $"'{product.Name}' is out of stock."
                        : $"Only {product.StockQuantity} of '{product.Name}' left in stock.");

                basket.Items.Add(ToBasketItem(product, quantity));
            }

            if (!ModelState.IsValid) return ValidationProblem();

            var saved = await basketRepository.UpdateBasketAsync(basket);
            return Ok(saved.ToDto(BaseUrl, products.ToDictionary(p => p.Key, p => p.Value.StockQuantity)));
        }

        // Call after signing in with the anonymous basket id (if any). Returns the user's basket, with the
        // anonymous basket's items added to it; use the returned id from then on.
        [Authorize]
        [HttpPost("merge")]
        public async Task<ActionResult<CustomerBasketDto>> MergeBasket(MergeBasketDto dto)
        {
            var userId = CurrentUserId!;
            var userBasket = await basketRepository.GetBasketByUserIdAsync(userId);

            var anonymous = dto.BasketId is null ? null : await basketRepository.GetBasketAsync(dto.BasketId);
            if (anonymous is not null && (!CanAccess(anonymous) || anonymous.Id == userBasket?.Id))
                anonymous = null;

            if (userBasket is null && anonymous is null)
                return Ok(new CustomerBasket { Id = dto.BasketId ?? Guid.NewGuid().ToString() }.ToDto(BaseUrl));

            var target = userBasket ?? anonymous!;
            var quantities = (userBasket?.Items ?? []).Concat(anonymous?.Items ?? [])
                                                      .GroupBy(i => i.ProductId)
                                                      .ToDictionary(g => g.Key, g => g.Sum(i => i.Quantity));

            // Cap merged quantities to what's in stock; drop products that are gone or sold out.
            var products = await LoadProductsAsync(quantities.Keys);
            var merged = new CustomerBasket { Id = target.Id, UserId = userId };
            foreach (var (productId, quantity) in quantities)
            {
                if (products.TryGetValue(productId, out var product) && product.StockQuantity > 0)
                    merged.Items.Add(ToBasketItem(product, Math.Min(quantity, Math.Min(product.StockQuantity, MaxQuantityPerLine))));
            }

            var saved = await basketRepository.UpdateBasketAsync(merged);
            if (anonymous is not null && userBasket is not null)
                await basketRepository.DeleteBasketAsync(anonymous.Id);

            return Ok(saved.ToDto(BaseUrl, products.ToDictionary(p => p.Key, p => p.Value.StockQuantity)));
        }

        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteBasket([StringLength(64)] string id)
        {
            var basket = await basketRepository.GetBasketAsync(id);
            if (basket is not null && !CanAccess(basket))
                return BasketNotFound(id);

            await basketRepository.DeleteBasketAsync(id);
            return NoContent();
        }

        private bool CanAccess(CustomerBasket basket) => basket.UserId is null || basket.UserId == CurrentUserId;

        // Someone else's basket looks the same as a missing one.
        private ActionResult BasketNotFound(string id) => ProblemResult(StatusCodes.Status404NotFound, $"Basket '{id}' was not found.");

        private async Task<Dictionary<int, Product>> LoadProductsAsync(IEnumerable<int> productIds)
        {
            var ids = productIds.Distinct().ToList();
            if (ids.Count == 0) return [];

            var products = await unitOfWork.Repository<Product>().GetAllWithSpecAsync(new ProductsByIdsSpecification(ids));
            return products.ToDictionary(p => p.Id);
        }

        private async Task<CustomerBasketDto> ToCurrentDtoAsync(CustomerBasket basket)
        {
            var products = await LoadProductsAsync(basket.Items.Select(i => i.ProductId));
            var current = new CustomerBasket
            {
                Id = basket.Id,
                Items = basket.Items
                              .Where(i => products.ContainsKey(i.ProductId))
                              .Select(i => ToBasketItem(products[i.ProductId], i.Quantity))
                              .ToList(),
            };
            return current.ToDto(BaseUrl, products.ToDictionary(p => p.Key, p => p.Value.StockQuantity));
        }

        private static BasketItem ToBasketItem(Product product, int quantity) => new()
        {
            ProductId = product.Id,
            ProductName = product.Name,
            PictureUrl = product.ImageUrl,
            Brand = product.Brand.Name,
            Category = product.Category.Name,
            Price = product.Price,
            Quantity = quantity,
        };
    }
}
