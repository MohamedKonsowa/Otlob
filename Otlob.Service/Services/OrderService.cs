namespace Otlob.Service.Services
{
    public class OrderService(
        IUnitOfWork unitOfWork,
        IBasketRepository basketRepository,
        IInventoryRepository inventoryRepository,
        ICouponRepository couponRepository,
        ICouponService couponService,
        IPaymentGateway paymentGateway,
        ICatalogCache catalogCache,
        IEntityUpdateRequestQueue entityUpdateRequests,
        ILogger<OrderService> logger) : IOrderService
    {
        private IGenericRepository<Order> Orders => unitOfWork.Repository<Order>();

        public async Task<Order> CreateOrderAsync(CreateOrderRequest request)
        {
            var basket = await basketRepository.GetBasketAsync(request.BasketId);

            // A basket claimed by another user is treated as not found, so basket ids can't be probed.
            if (basket is null || (basket.UserId is not null && basket.UserId != request.BuyerUserId))
                throw new NotFoundException($"Basket '{request.BasketId}' was not found.");

            if (basket.Items.Count == 0)
                throw new BadRequestException("The basket is empty.");

            if (request.PaymentMethod == PaymentMethod.Card && !paymentGateway.IsEnabled)
                throw new BadRequestException("Card payments are not available. Choose cash on delivery.");

            var deliveryMethod = await unitOfWork.Repository<DeliveryMethod>().GetById(request.DeliveryMethodId)
                ?? throw new BadRequestException($"Delivery method {request.DeliveryMethodId} does not exist.");

            var lines = basket.Items
                              .GroupBy(i => i.ProductId)
                              .Select(g => (ProductId: g.Key, Quantity: g.Sum(i => i.Quantity)))
                              .ToList();

            await using var transaction = await unitOfWork.BeginTransactionAsync();

            // Prices come from the catalog, never from the basket the client sent.
            var productRepository = unitOfWork.Repository<Product>();
            var orderItems = new List<OrderItem>();
            foreach (var (productId, quantity) in lines)
            {
                if (quantity < 1)
                    throw new BadRequestException($"Quantity for product {productId} must be at least 1.");

                var product = await productRepository.GetById(productId)
                    ?? throw new BadRequestException($"Product {productId} is no longer available.");

                if (!await inventoryRepository.TryReserveStockAsync(productId, quantity))
                {
                    throw new BadRequestException(product.StockQuantity == 0
                        ? $"'{product.Name}' is out of stock."
                        : $"Only {product.StockQuantity} of '{product.Name}' left in stock.");
                }

                orderItems.Add(new OrderItem
                {
                    Product = new ProductItemOrdered
                    {
                        ProductId = product.Id,
                        ProductName = product.Name,
                        PictureUrl = product.ImageUrl,
                    },
                    Price = product.Price,
                    Quantity = quantity,
                });
            }

            var subtotal = orderItems.Sum(i => i.Price * i.Quantity);

            CouponQuote? quote = null;
            if (!string.IsNullOrWhiteSpace(request.CouponCode))
            {
                quote = await couponService.QuoteAsync(request.CouponCode, subtotal);
                if (!await couponRepository.TryUseAsync(quote.Coupon.Id))
                    throw new BadRequestException("This coupon has been fully used.");
            }

            var order = new Order
            {
                BuyerEmail = request.BuyerEmail,
                BuyerUserId = request.BuyerUserId,
                ShippingAddress = request.ShippingAddress,
                DeliveryMethodId = deliveryMethod.Id,
                DeliveryMethod = deliveryMethod,
                ShippingPrice = deliveryMethod.Cost,
                Items = orderItems,
                Subtotal = subtotal,
                CouponCode = quote?.Coupon.Code,
                Discount = quote?.Discount ?? 0m,
                PaymentMethod = request.PaymentMethod,
            };

            await Orders.Add(order);

            // Queued in the same transaction: the product and customer stats are updated
            // (by the background processor) only if the order is really saved.
            foreach (var update in OrderStatsUpdateRequests.ForPlacedOrder(order))
                entityUpdateRequests.Enqueue(update);

            await unitOfWork.SaveChangesAsync();
            await transaction.CommitAsync();

            await basketRepository.DeleteBasketAsync(request.BasketId);
            await catalogCache.InvalidateAsync();

            return order;
        }

        public async Task<IReadOnlyList<Order>> GetOrdersForUserAsync(string buyerEmail)
            => await Orders.GetAllWithSpecAsync(new OrderWithItemsAndDeliverySpecification(buyerEmail));

        public async Task<Order?> GetOrderByIdForUserAsync(int orderId, string buyerEmail)
            => await Orders.GetEntityWithSpecAsync(new OrderWithItemsAndDeliverySpecification(orderId, buyerEmail));

        public async Task<IReadOnlyList<DeliveryMethod>> GetDeliveryMethodsAsync()
            => await unitOfWork.Repository<DeliveryMethod>().GetAll();

        public async Task<Order> CancelOrderForUserAsync(int orderId, string buyerEmail)
        {
            var order = await GetOrderByIdForUserAsync(orderId, buyerEmail)
                ?? throw new NotFoundException($"Order {orderId} was not found.");

            if (!OrderStatusRules.CanBeCancelledByCustomer(order.Status))
                throw new BadRequestException($"A {order.Status} order can't be cancelled. Contact us if you need help.");

            await CancelAsync(order);
            return order;
        }

        public async Task<(IReadOnlyList<Order> Orders, int Count)> GetOrdersAsync(AdminOrderSpecParams specParams)
        {
            var orders = await Orders.GetAllWithSpecAsync(new OrderWithItemsAndDeliverySpecification(specParams));
            var count = await Orders.CountAsync(new AdminOrderCountSpecification(specParams));
            return (orders, count);
        }

        public async Task<Order?> GetOrderByIdAsync(int orderId)
            => await Orders.GetEntityWithSpecAsync(new OrderWithItemsAndDeliverySpecification(orderId));

        public async Task<Order> UpdateStatusAsync(int orderId, OrderStatus status)
        {
            var order = await GetOrderByIdAsync(orderId)
                ?? throw new NotFoundException($"Order {orderId} was not found.");

            if (order.Status == status)
                return order;

            if (!OrderStatusRules.CanAdminChange(order, status))
            {
                var hint = order.Status == OrderStatus.Pending && order.PaymentMethod == PaymentMethod.Card && status == OrderStatus.Confirmed
                    ? " Card orders are confirmed by payment."
                    : string.Empty;
                throw new BadRequestException($"An order can't go from {order.Status} to {status}.{hint}");
            }

            if (status == OrderStatus.Cancelled)
            {
                await CancelAsync(order);
                return order;
            }

            order.Status = status;
            order.UpdatedAt = DateTimeOffset.UtcNow;
            await unitOfWork.SaveChangesAsync();
            return order;
        }

        public async Task<int> CancelUnpaidCardOrdersPlacedBeforeAsync(DateTimeOffset cutoff)
        {
            var orders = await Orders.GetAllWithSpecAsync(new UnpaidCardOrdersSpecification(cutoff));
            var cancelled = 0;
            foreach (var stale in orders)
            {
                // The list query doesn't track entities; reload each one so the cancellation is saved.
                var order = await GetOrderByIdAsync(stale.Id);
                if (order is null || !OrderStatusRules.AwaitsCardPayment(order))
                    continue;

                await CancelAsync(order);
                cancelled++;
            }
            return cancelled;
        }

        // Puts the stock and coupon use back, refunds a paid card order, and marks the order cancelled.
        private async Task CancelAsync(Order order)
        {
            if (order.PaymentIntentId is not null)
            {
                if (order.PaidAt is not null)
                {
                    // Refund before cancelling: if the refund fails, the order stays as it was and the admin can retry.
                    await paymentGateway.RefundAsync(order.PaymentIntentId);
                }
                else
                {
                    try
                    {
                        await paymentGateway.CancelPaymentIntentAsync(order.PaymentIntentId);
                    }
                    catch (Exception ex)
                    {
                        // Not fatal: a payment that still arrives for a cancelled order is refunded by the webhook.
                        logger.LogWarning(ex, "Could not cancel payment intent {PaymentIntentId} for order {OrderId}", order.PaymentIntentId, order.Id);
                    }
                }
            }

            await using (var transaction = await unitOfWork.BeginTransactionAsync())
            {
                foreach (var item in order.Items)
                    await inventoryRepository.ReleaseStockAsync(item.Product.ProductId, item.Quantity);

                if (order.CouponCode is not null)
                    await couponRepository.ReleaseUseAsync(order.CouponCode);

                order.Status = OrderStatus.Cancelled;
                order.UpdatedAt = DateTimeOffset.UtcNow;

                foreach (var update in OrderStatsUpdateRequests.ForCancelledOrder(order))
                    entityUpdateRequests.Enqueue(update);

                await unitOfWork.SaveChangesAsync();
                await transaction.CommitAsync();
            }

            await catalogCache.InvalidateAsync();
        }
    }
}
