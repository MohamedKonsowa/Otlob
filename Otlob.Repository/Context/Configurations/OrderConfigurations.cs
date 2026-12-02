namespace Otlob.Repository.Context.Configurations
{
    public class OrderConfiguration : IEntityTypeConfiguration<Order>
    {
        public void Configure(EntityTypeBuilder<Order> builder)
        {
            builder.Property(o => o.BuyerEmail).IsRequired().HasMaxLength(256);
            builder.HasIndex(o => o.BuyerEmail);

            builder.Property(o => o.BuyerUserId).HasMaxLength(450);
            builder.HasIndex(o => o.BuyerUserId);

            builder.Property(o => o.Status)
                   .HasConversion<string>()
                   .HasMaxLength(20);

            builder.Property(o => o.Subtotal).HasPrecision(18, 2);
            builder.Property(o => o.Discount).HasPrecision(18, 2);
            builder.Property(o => o.ShippingPrice).HasPrecision(18, 2);
            builder.Property(o => o.CouponCode).HasMaxLength(50);

            builder.Property(o => o.PaymentMethod)
                   .HasConversion<string>()
                   .HasMaxLength(20);

            builder.Property(o => o.PaymentIntentId).HasMaxLength(100);
            builder.HasIndex(o => o.PaymentIntentId)
                   .IsUnique()
                   .HasFilter("[PaymentIntentId] IS NOT NULL");

            builder.HasIndex(o => new { o.Status, o.OrderDate });

            builder.OwnsOne(o => o.ShippingAddress, address =>
            {
                address.Property(a => a.FirstName).HasMaxLength(100);
                address.Property(a => a.LastName).HasMaxLength(100);
                address.Property(a => a.Street).HasMaxLength(200);
                address.Property(a => a.City).HasMaxLength(100);
                address.Property(a => a.Country).HasMaxLength(100);
            });
            builder.Navigation(o => o.ShippingAddress).IsRequired();

            builder.HasOne(o => o.DeliveryMethod)
                   .WithMany()
                   .HasForeignKey(o => o.DeliveryMethodId)
                   .OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(o => o.Items)
                   .WithOne()
                   .HasForeignKey("OrderId")
                   .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class OrderItemConfiguration : IEntityTypeConfiguration<OrderItem>
    {
        public void Configure(EntityTypeBuilder<OrderItem> builder)
        {
            builder.OwnsOne(i => i.Product, product =>
            {
                product.Property(p => p.ProductName).HasMaxLength(200);
                product.Property(p => p.PictureUrl).HasMaxLength(500);
            });
            builder.Navigation(i => i.Product).IsRequired();

            builder.Property(i => i.Price).HasPrecision(18, 2);
        }
    }

    public class DeliveryMethodConfiguration : IEntityTypeConfiguration<DeliveryMethod>
    {
        public void Configure(EntityTypeBuilder<DeliveryMethod> builder)
        {
            builder.Property(d => d.ShortName).IsRequired().HasMaxLength(50);
            builder.Property(d => d.Description).HasMaxLength(500);
            builder.Property(d => d.DeliveryTime).HasMaxLength(100);
            builder.Property(d => d.Cost).HasPrecision(18, 2);
        }
    }
}
