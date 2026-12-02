namespace Otlob.Core.Entities.Orders
{
    // A copy of the address at the time the order was placed, stored on the order row (owned type).
    public class OrderAddress
    {
        public string FirstName { get; set; } = string.Empty;
        public string LastName { get; set; } = string.Empty;
        public string Street { get; set; } = string.Empty;
        public string City { get; set; } = string.Empty;
        public string Country { get; set; } = string.Empty;
    }
}
