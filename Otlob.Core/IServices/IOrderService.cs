using Otlob.Core.Specifications.OrderSpecs;

namespace Otlob.Core.IServices
{
    public interface IOrderService
    {
        // Builds an order from the basket using current catalog prices, takes the items out of stock,
        // applies the coupon, then deletes the basket.
        Task<Order> CreateOrderAsync(CreateOrderRequest request);

        Task<IReadOnlyList<Order>> GetOrdersForUserAsync(string buyerEmail);

        Task<Order?> GetOrderByIdForUserAsync(int orderId, string buyerEmail);

        Task<IReadOnlyList<DeliveryMethod>> GetDeliveryMethodsAsync();

        // Customer cancellation: only before the order is paid or confirmed.
        Task<Order> CancelOrderForUserAsync(int orderId, string buyerEmail);

        // Admin
        Task<(IReadOnlyList<Order> Orders, int Count)> GetOrdersAsync(AdminOrderSpecParams specParams);
        Task<Order?> GetOrderByIdAsync(int orderId);
        Task<Order> UpdateStatusAsync(int orderId, OrderStatus status);

        // Cancels card orders that are still unpaid after the cutoff. Returns how many were cancelled.
        Task<int> CancelUnpaidCardOrdersPlacedBeforeAsync(DateTimeOffset cutoff);
    }

    public record CreateOrderRequest(
        string BuyerEmail,
        string BuyerUserId,
        string BasketId,
        int DeliveryMethodId,
        OrderAddress ShippingAddress,
        PaymentMethod PaymentMethod,
        string? CouponCode);
}
