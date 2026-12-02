namespace Otlob.Core.Entities.Orders
{
    public enum OrderStatus
    {
        // Placed. Card orders wait for payment; cash-on-delivery orders wait for an admin to confirm.
        Pending,

        // Set by the payment webhook.
        PaymentReceived,
        PaymentFailed,

        Confirmed,
        Shipped,
        Delivered,
        Cancelled
    }

    public enum PaymentMethod
    {
        CashOnDelivery,
        Card
    }

    public static class OrderStatusRules
    {
        // Which status changes an admin may make. Payment statuses are only set by the payment webhook.
        public static bool CanAdminChange(Order order, OrderStatus to) => (order.Status, to) switch
        {
            // An unpaid card order can't be confirmed; it has to be paid first.
            (OrderStatus.Pending, OrderStatus.Confirmed) => order.PaymentMethod == PaymentMethod.CashOnDelivery,
            (OrderStatus.PaymentReceived, OrderStatus.Confirmed) => true,
            (OrderStatus.PaymentReceived, OrderStatus.Shipped) => true,
            (OrderStatus.Confirmed, OrderStatus.Shipped) => true,
            (OrderStatus.Shipped, OrderStatus.Delivered) => true,
            (_, OrderStatus.Cancelled) => CanBeCancelledByAdmin(order.Status),
            _ => false,
        };

        public static bool CanBeCancelledByAdmin(OrderStatus status)
            => status is OrderStatus.Pending or OrderStatus.PaymentFailed or OrderStatus.PaymentReceived or OrderStatus.Confirmed;

        // Customers can only cancel before the order is paid or confirmed.
        public static bool CanBeCancelledByCustomer(OrderStatus status)
            => status is OrderStatus.Pending or OrderStatus.PaymentFailed;

        public static bool AwaitsCardPayment(Order order)
            => order.PaymentMethod == PaymentMethod.Card && order.Status is OrderStatus.Pending or OrderStatus.PaymentFailed;
    }
}
