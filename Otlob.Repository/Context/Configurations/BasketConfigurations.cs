namespace Otlob.Repository.Context.Configurations
{
    public class CustomerBasketConfiguration : IEntityTypeConfiguration<CustomerBasket>
    {
        public void Configure(EntityTypeBuilder<CustomerBasket> builder)
        {
            builder.Property(b => b.Id).HasMaxLength(64);
            builder.HasIndex(b => b.UpdatedAt);

            builder.Property(b => b.UserId).HasMaxLength(450);
            builder.HasIndex(b => b.UserId);

            builder.HasMany(b => b.Items)
                   .WithOne()
                   .HasForeignKey(i => i.CustomerBasketId)
                   .OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class BasketItemConfiguration : IEntityTypeConfiguration<BasketItem>
    {
        public void Configure(EntityTypeBuilder<BasketItem> builder)
        {
            builder.Property(i => i.ProductName).IsRequired().HasMaxLength(200);
            builder.Property(i => i.PictureUrl).HasMaxLength(500);
            builder.Property(i => i.Brand).HasMaxLength(100);
            builder.Property(i => i.Category).HasMaxLength(100);
            builder.Property(i => i.Price).HasPrecision(18, 2);
        }
    }
}
