using Microsoft.AspNetCore.Identity;

namespace Otlob.Core.Entities.Identity
{
    public class AppUser : IdentityUser
    {
        public string DisplayName { get; set; } = string.Empty;

        public Address? Address { get; set; }

        // Cached columns kept up to date by entity update requests queued when the user's orders
        // are placed or cancelled. Cancelled orders don't count.
        public int OrdersCount { get; set; }
        public decimal TotalSpent { get; set; }
        public DateTimeOffset? LastOrderDate { get; set; }
    }
}
