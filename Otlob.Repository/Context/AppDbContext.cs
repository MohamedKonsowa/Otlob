namespace Otlob.Repository.Context
{
    public class AppDbContext : DbContext
    {
        public AppDbContext(DbContextOptions<AppDbContext> options) : base(options)
        {
        }

        public DbSet<Product> Products => Set<Product>();
        public DbSet<Brand> Brands => Set<Brand>();
        public DbSet<Category> Categories => Set<Category>();
        public DbSet<ProductImage> ProductImages => Set<ProductImage>();
        public DbSet<ProductReview> ProductReviews => Set<ProductReview>();
        public DbSet<WishlistItem> WishlistItems => Set<WishlistItem>();
        public DbSet<Coupon> Coupons => Set<Coupon>();

        public DbSet<CustomerBasket> CustomerBaskets => Set<CustomerBasket>();
        public DbSet<BasketItem> BasketItems => Set<BasketItem>();

        public DbSet<Order> Orders => Set<Order>();
        public DbSet<OrderItem> OrderItems => Set<OrderItem>();
        public DbSet<DeliveryMethod> DeliveryMethods => Set<DeliveryMethod>();

        public DbSet<EntityUpdateRequest> EntitiesUpdateRequests => Set<EntityUpdateRequest>();

        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            base.OnModelCreating(modelBuilder);

            // Picks up every IEntityTypeConfiguration<T> in Context/Configurations.
            modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly, type => type.Namespace == typeof(Configurations.ProductConfiguration).Namespace);

            // The EntitiesUpdateRequests queue (EntityUpdateRequests.EntityFrameworkCore package).
            modelBuilder.AddEntityUpdateRequests();
        }
    }
}
