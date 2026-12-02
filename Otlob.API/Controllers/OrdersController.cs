namespace Otlob.API.Controllers
{
    [Authorize]
    public class OrdersController(IOrderService orderService) : BaseApiController
    {
        // Places an order from the basket; the basket is emptied afterwards.
        // Card orders then need POST /api/payments/{orderId}; cash-on-delivery orders wait for an admin to confirm.
        [HttpPost]
        public async Task<ActionResult<OrderDto>> CreateOrder(CreateOrderDto dto)
        {
            if (string.IsNullOrEmpty(CurrentUserEmail) || CurrentUserId is null) return Unauthorized();

            var order = await orderService.CreateOrderAsync(new CreateOrderRequest(
                CurrentUserEmail,
                CurrentUserId,
                dto.BasketId,
                dto.DeliveryMethodId,
                dto.ShipToAddress.ToOrderAddress(),
                dto.PaymentMethod,
                dto.CouponCode));

            return CreatedAtAction(nameof(GetOrder), new { id = order.Id }, order.ToDto(BaseUrl));
        }

        [HttpGet]
        public async Task<ActionResult<IReadOnlyList<OrderDto>>> GetOrders()
        {
            var orders = await orderService.GetOrdersForUserAsync(CurrentUserEmail);
            return Ok(orders.Select(o => o.ToDto(BaseUrl)).ToList());
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<OrderDto>> GetOrder(int id)
        {
            var order = await orderService.GetOrderByIdForUserAsync(id, CurrentUserEmail);
            if (order is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Order {id} was not found.");

            return Ok(order.ToDto(BaseUrl));
        }

        // Customers can cancel until the order is paid or confirmed. Stock and coupon uses are given back.
        [HttpPost("{id:int}/cancel")]
        public async Task<ActionResult<OrderDto>> CancelOrder(int id)
        {
            var order = await orderService.CancelOrderForUserAsync(id, CurrentUserEmail);
            return Ok(order.ToDto(BaseUrl));
        }

        [AllowAnonymous]
        [OutputCache(PolicyName = OutputCacheCatalogCache.PolicyName)]
        [HttpGet("delivery-methods")]
        public async Task<ActionResult<IReadOnlyList<DeliveryMethodDto>>> GetDeliveryMethods()
        {
            var deliveryMethods = await orderService.GetDeliveryMethodsAsync();
            return Ok(deliveryMethods.OrderBy(d => d.Cost).Select(d => d.ToDto()).ToList());
        }
    }
}
