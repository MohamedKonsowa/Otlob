namespace Otlob.Core.Entities.Orders
{
    public class DeliveryMethod : BaseEntity
    {
        public string ShortName { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string DeliveryTime { get; set; } = string.Empty;
        public decimal Cost { get; set; }
    }
}
