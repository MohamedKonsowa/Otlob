namespace Otlob.API.Controllers
{
    [Authorize(Roles = Roles.Admin)]
    [Route("api/admin/orders")]
    public class AdminOrdersController(IOrderService orderService) : BaseApiController
    {
        // GET api/admin/orders?status=Pending&search=someone@example.com&pageIndex=1&pageSize=20
        [HttpGet]
        public async Task<ActionResult<Pagination<OrderDto>>> GetOrders([FromQuery] AdminOrderSpecParams specParams)
        {
            var (orders, count) = await orderService.GetOrdersAsync(specParams);
            var data = orders.Select(o => o.ToDto(BaseUrl, forAdmin: true)).ToList();
            return Ok(new Pagination<OrderDto>(specParams.PageIndex, specParams.PageSize, count, data));
        }

        [HttpGet("{id:int}")]
        public async Task<ActionResult<OrderDto>> GetOrder(int id)
        {
            var order = await orderService.GetOrderByIdAsync(id);
            if (order is null)
                return ProblemResult(StatusCodes.Status404NotFound, $"Order {id} was not found.");

            return Ok(order.ToDto(BaseUrl, forAdmin: true));
        }

        // Moves an order along: Pending (cash) or PaymentReceived -> Confirmed -> Shipped -> Delivered,
        // or Cancelled (paid card orders are refunded).
        [HttpPut("{id:int}/status")]
        public async Task<ActionResult<OrderDto>> UpdateStatus(int id, UpdateOrderStatusDto dto)
        {
            var order = await orderService.UpdateStatusAsync(id, dto.Status!.Value);
            return Ok(order.ToDto(BaseUrl, forAdmin: true));
        }
    }
}
