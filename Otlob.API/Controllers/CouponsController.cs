namespace Otlob.API.Controllers
{
    public class CouponsController(ICouponService couponService, IBasketRepository basketRepository, IUnitOfWork unitOfWork) : BaseApiController
    {
        // Shows what a coupon would take off the basket at current prices. The order applies it for real.
        [HttpPost("quote")]
        public async Task<ActionResult<CouponQuoteDto>> Quote(CouponQuoteRequestDto dto)
        {
            var basket = await basketRepository.GetBasketAsync(dto.BasketId);
            if (basket is null || (basket.UserId is not null && basket.UserId != CurrentUserId))
                return ProblemResult(StatusCodes.Status404NotFound, $"Basket '{dto.BasketId}' was not found.");

            var ids = basket.Items.Select(i => i.ProductId).Distinct().ToList();
            var prices = ids.Count == 0
                ? []
                : (await unitOfWork.Repository<Product>().GetAllWithSpecAsync(new ProductsByIdsSpecification(ids))).ToDictionary(p => p.Id, p => p.Price);

            var subtotal = basket.Items.Where(i => prices.ContainsKey(i.ProductId)).Sum(i => prices[i.ProductId] * i.Quantity);
            var quote = await couponService.QuoteAsync(dto.Code, subtotal);

            return Ok(new CouponQuoteDto
            {
                Code = quote.Coupon.Code,
                Description = quote.Coupon.Description,
                Subtotal = quote.Subtotal,
                Discount = quote.Discount,
                SubtotalAfterDiscount = quote.Subtotal - quote.Discount,
            });
        }
    }

    [Authorize(Roles = Roles.Admin)]
    [Route("api/admin/coupons")]
    public class AdminCouponsController(IUnitOfWork unitOfWork) : BaseApiController
    {
        private IGenericRepository<Coupon> Coupons => unitOfWork.Repository<Coupon>();

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<CouponDto>>> GetCoupons()
        {
            var coupons = await Coupons.GetAll();
            return Ok(coupons.OrderBy(c => c.Code).Select(c => c.ToDto()).ToList());
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<CouponDto>> GetCoupon(int id)
        {
            var coupon = await Coupons.GetById(id);
            return coupon is null
                ? ProblemResult(StatusCodes.Status404NotFound, $"Coupon {id} was not found.")
                : Ok(coupon.ToDto());
        }

        [HttpPost]
        public async Task<ActionResult<CouponDto>> CreateCoupon(CouponUpsertDto dto)
        {
            var code = Coupon.NormalizeCode(dto.Code);
            if (await Coupons.GetAnyByPredicate(c => c.Code == code) is not null)
                return ProblemResult(StatusCodes.Status409Conflict, $"Coupon '{code}' already exists.");

            var coupon = new Coupon();
            dto.Apply(coupon);
            await Coupons.Add(coupon);
            await unitOfWork.SaveChangesAsync();

            return CreatedAtAction(nameof(GetCoupon), new { id = coupon.Id }, coupon.ToDto());
        }

        // TimesUsed is kept; everything else is replaced.
        [HttpPut("{id:int}")]
        public async Task<ActionResult<CouponDto>> UpdateCoupon(int id, CouponUpsertDto dto)
        {
            var coupon = await Coupons.GetById(id);
            if (coupon is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Coupon {id} was not found.");

            var code = Coupon.NormalizeCode(dto.Code);
            if (await Coupons.GetAnyByPredicate(c => c.Code == code && c.Id != id) is not null)
                return ProblemResult(StatusCodes.Status409Conflict, $"Coupon '{code}' already exists.");

            dto.Apply(coupon);
            await unitOfWork.SaveChangesAsync();
            return Ok(coupon.ToDto());
        }

        // Orders that used the coupon keep their discount and code.
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> DeleteCoupon(int id)
        {
            var coupon = await Coupons.GetById(id);
            if (coupon is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Coupon {id} was not found.");

            Coupons.Delete(coupon);
            await unitOfWork.SaveChangesAsync();
            return NoContent();
        }
    }
}
