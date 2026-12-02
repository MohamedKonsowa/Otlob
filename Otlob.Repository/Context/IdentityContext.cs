using Microsoft.AspNetCore.Identity.EntityFrameworkCore;

namespace Otlob.Repository.Context
{
    public class IdentityContext : IdentityDbContext<AppUser>
    {
        public IdentityContext(DbContextOptions<IdentityContext> options) : base(options)
        {
        }

        public DbSet<Address> Addresses => Set<Address>();
        public DbSet<RefreshToken> RefreshTokens => Set<RefreshToken>();

        protected override void OnModelCreating(ModelBuilder builder)
        {
            base.OnModelCreating(builder);

            builder.Entity<AppUser>(user =>
            {
                user.Property(u => u.DisplayName).HasMaxLength(100);
                user.Property(u => u.TotalSpent).HasPrecision(18, 2);

                user.HasOne(u => u.Address)
                    .WithOne(a => a.AppUser)
                    .HasForeignKey<Address>(a => a.AppUserId)
                    .OnDelete(DeleteBehavior.Cascade);
            });

            builder.Entity<Address>(address =>
            {
                address.Property(a => a.FirstName).HasMaxLength(100);
                address.Property(a => a.LastName).HasMaxLength(100);
                address.Property(a => a.Street).HasMaxLength(200);
                address.Property(a => a.City).HasMaxLength(100);
                address.Property(a => a.Country).HasMaxLength(100);
            });

            builder.Entity<RefreshToken>(token =>
            {
                token.Property(t => t.AppUserId).IsRequired().HasMaxLength(450);
                token.Property(t => t.TokenHash).IsRequired().HasMaxLength(64);
                token.Property(t => t.ReplacedByTokenHash).HasMaxLength(64);
                token.HasIndex(t => t.TokenHash).IsUnique();

                token.HasOne<AppUser>()
                     .WithMany()
                     .HasForeignKey(t => t.AppUserId)
                     .OnDelete(DeleteBehavior.Cascade);
            });
        }
    }
}
