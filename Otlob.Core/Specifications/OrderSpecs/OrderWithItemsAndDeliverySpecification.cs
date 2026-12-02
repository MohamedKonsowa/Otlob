namespace Otlob.Core.Specifications.OrderSpecs
{
    public class OrderWithItemsAndDeliverySpecification : BaseSpecification<Order>
    {
        // All orders of one buyer, newest first.
        public OrderWithItemsAndDeliverySpecification(string buyerEmail)
            : base(o => o.BuyerEmail == buyerEmail)
        {
            AddIncludes();
            AddOrderByDescending(o => o.OrderDate);
        }

        // One order, only if it belongs to the buyer.
        public OrderWithItemsAndDeliverySpecification(int orderId, string buyerEmail)
            : base(o => o.Id == orderId && o.BuyerEmail == buyerEmail)
        {
            AddIncludes();
        }

        // One order by id (admin).
        public OrderWithItemsAndDeliverySpecification(int orderId)
            : base(o => o.Id == orderId)
        {
            AddIncludes();
        }

        // A page of all orders (admin).
        public OrderWithItemsAndDeliverySpecification(AdminOrderSpecParams specParams)
            : base(AdminOrderFilter.For(specParams))
        {
            AddIncludes();
            AddOrderByDescending(o => o.OrderDate);
            ApplyPaging(specParams.Skip, specParams.PageSize);
        }

        protected OrderWithItemsAndDeliverySpecification(Expression<Func<Order, bool>> criteria)
            : base(criteria)
        {
            AddIncludes();
        }

        private void AddIncludes()
        {
            AddInclude(o => o.DeliveryMethod);
            AddInclude(o => o.Items);
        }
    }

    public class OrderByPaymentIntentSpecification(string paymentIntentId)
        : OrderWithItemsAndDeliverySpecification(o => o.PaymentIntentId == paymentIntentId);

    // Card orders still waiting for payment that were placed before the cutoff.
    public class UnpaidCardOrdersSpecification(DateTimeOffset placedBefore)
        : OrderWithItemsAndDeliverySpecification(o =>
            o.PaymentMethod == PaymentMethod.Card &&
            (o.Status == OrderStatus.Pending || o.Status == OrderStatus.PaymentFailed) &&
            o.OrderDate < placedBefore);

    public class AdminOrderCountSpecification(AdminOrderSpecParams specParams)
        : BaseSpecification<Order>(AdminOrderFilter.For(specParams));

    // Query-string parameters for GET /api/admin/orders.
    public class AdminOrderSpecParams : PagingParams
    {
        public OrderStatus? Status { get; set; }

        private string? _search;

        // Matches the buyer's email, or an exact order number.
        public string? Search
        {
            get => _search;
            set => _search = string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        }
    }

    internal static class AdminOrderFilter
    {
        public static Expression<Func<Order, bool>> For(AdminOrderSpecParams specParams)
        {
            var status = specParams.Status;
            var search = specParams.Search;
            var orderId = int.TryParse(search?.TrimStart('#'), out var id) ? id : (int?)null;

            return o =>
                (!status.HasValue || o.Status == status) &&
                (search == null || o.BuyerEmail.Contains(search) || (orderId.HasValue && o.Id == orderId));
        }
    }
}
