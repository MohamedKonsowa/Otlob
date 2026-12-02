namespace Otlob.Repository.Context.Configurations
{
    public class ProductConfiguration : IEntityTypeConfiguration<Product>
    {
        public void Configure(EntityTypeBuilder<Product> builder)
        {
            // Stock is decremented with a conditional UPDATE; the check constraint is a last line of defence against overselling.
            builder.ToTable(t => t.HasCheckConstraint("CK_Products_StockQuantity", "[StockQuantity] >= 0"));

            builder.Property(p => p.Name).IsRequired().HasMaxLength(200);
            builder.Property(p => p.Description).IsRequired().HasMaxLength(2000);
            builder.Property(p => p.Price).HasPrecision(18, 2);
            builder.Property(p => p.ImageUrl).IsRequired().HasMaxLength(500);
            builder.Property(p => p.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");

            builder.HasIndex(p => p.Name);
            builder.HasIndex(p => p.Price);

            // Restrict: a brand or category can't be deleted while products still use it.
            builder.HasOne(p => p.Brand).WithMany().HasForeignKey(p => p.BrandId).OnDelete(DeleteBehavior.Restrict);
            builder.HasOne(p => p.Category).WithMany().HasForeignKey(p => p.CategoryId).OnDelete(DeleteBehavior.Restrict);

            builder.HasMany(p => p.Images).WithOne().HasForeignKey(i => i.ProductId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class ProductImageConfiguration : IEntityTypeConfiguration<ProductImage>
    {
        public void Configure(EntityTypeBuilder<ProductImage> builder)
        {
            builder.Property(i => i.Url).IsRequired().HasMaxLength(500);
        }
    }

    public class BrandConfiguration : IEntityTypeConfiguration<Brand>
    {
        public void Configure(EntityTypeBuilder<Brand> builder)
        {
            builder.Property(b => b.Name).IsRequired().HasMaxLength(100);
            builder.HasIndex(b => b.Name).IsUnique();
        }
    }

    public class CategoryConfiguration : IEntityTypeConfiguration<Category>
    {
        public void Configure(EntityTypeBuilder<Category> builder)
        {
            builder.Property(c => c.Name).IsRequired().HasMaxLength(100);
            builder.HasIndex(c => c.Name).IsUnique();
        }
    }

    public class ProductReviewConfiguration : IEntityTypeConfiguration<ProductReview>
    {
        public void Configure(EntityTypeBuilder<ProductReview> builder)
        {
            builder.ToTable(t => t.HasCheckConstraint("CK_ProductReviews_Rating", "[Rating] BETWEEN 1 AND 5"));

            builder.Property(r => r.UserId).IsRequired().HasMaxLength(450);
            builder.Property(r => r.DisplayName).IsRequired().HasMaxLength(100);
            builder.Property(r => r.Comment).HasMaxLength(2000);

            builder.HasIndex(r => new { r.ProductId, r.UserId }).IsUnique();

            builder.HasOne<Product>().WithMany().HasForeignKey(r => r.ProductId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class WishlistItemConfiguration : IEntityTypeConfiguration<WishlistItem>
    {
        public void Configure(EntityTypeBuilder<WishlistItem> builder)
        {
            builder.Property(w => w.UserId).IsRequired().HasMaxLength(450);
            builder.HasIndex(w => new { w.UserId, w.ProductId }).IsUnique();

            builder.HasOne(w => w.Product).WithMany().HasForeignKey(w => w.ProductId).OnDelete(DeleteBehavior.Cascade);
        }
    }

    public class CouponConfiguration : IEntityTypeConfiguration<Coupon>
    {
        public void Configure(EntityTypeBuilder<Coupon> builder)
        {
            builder.ToTable(t => t.HasCheckConstraint("CK_Coupons_TimesUsed", "[TimesUsed] >= 0"));

            builder.Property(c => c.Code).IsRequired().HasMaxLength(50);
            builder.HasIndex(c => c.Code).IsUnique();

            builder.Property(c => c.Description).HasMaxLength(200);
            builder.Property(c => c.DiscountType).HasConversion<string>().HasMaxLength(20);
            builder.Property(c => c.Value).HasPrecision(18, 2);
            builder.Property(c => c.MinimumSubtotal).HasPrecision(18, 2);
        }
    }
}
