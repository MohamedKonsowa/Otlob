using EntityUpdateRequests;
using Otlob.Core.Entities.Identity;

namespace Otlob.Service.Services
{
    // The entity update requests an order causes. Every mode used here is order-independent
    // (increment, decrement, maximum), so the result is the same whatever order they're applied in.
    public static class OrderStatsUpdateRequests
    {
        public static IEnumerable<EntityUpdateRequest> ForPlacedOrder(Order order)
        {
            foreach (var item in order.Items)
            {
                yield return EntityUpdateRequest.For<Product>(item.Product.ProductId)
                    .Increment(p => p.SoldQuantity, item.Quantity)
                    .Maximum(p => p.LastOrderedAt, order.OrderDate);
            }

            if (order.BuyerUserId is not null)
            {
                yield return EntityUpdateRequest.For<AppUser>(order.BuyerUserId)
                    .Increment(u => u.OrdersCount, 1)
                    .Increment(u => u.TotalSpent, order.GetTotal())
                    .Maximum(u => u.LastOrderDate, order.OrderDate);
            }
        }

        // Undoes the counts of a placed order. The "last ordered" dates are left as they are.
        public static IEnumerable<EntityUpdateRequest> ForCancelledOrder(Order order)
        {
            foreach (var item in order.Items)
            {
                yield return EntityUpdateRequest.For<Product>(item.Product.ProductId)
                    .Decrement(p => p.SoldQuantity, item.Quantity);
            }

            if (order.BuyerUserId is not null)
            {
                yield return EntityUpdateRequest.For<AppUser>(order.BuyerUserId)
                    .Decrement(u => u.OrdersCount, 1)
                    .Decrement(u => u.TotalSpent, order.GetTotal());
            }
        }
    }
}
