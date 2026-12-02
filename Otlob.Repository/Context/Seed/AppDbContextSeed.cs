namespace Otlob.Repository.Context.Seed
{
    // Fills an empty catalog with demo data. Each table is only seeded while it's empty, so it's safe to run on every start.
    public static class AppDbContextSeed
    {
        private const string ElectronicsImage = "images/products/electronics.svg";
        private const string FashionImage = "images/products/fashion.svg";
        private const string HomeImage = "images/products/home.svg";
        private const string SportsImage = "images/products/sports.svg";

        private static readonly string[] BrandNames = ["Nova", "Lumen", "Atlas", "Verde", "Kairo", "Pulse"];

        private static readonly string[] CategoryNames = ["Electronics", "Fashion", "Home & Kitchen", "Sports & Outdoors"];

        private static readonly (string Name, string Description, decimal Price, int Stock, string Brand, string Category, string Image)[] Products =
        [
            ("Nova X1 Smartphone", "6.5-inch OLED display, 128 GB storage and an all-day battery.", 12999m, 40, "Nova", "Electronics", ElectronicsImage),
            ("Nova Buds Pro", "Wireless earbuds with active noise cancelling and a charging case.", 2499m, 75, "Nova", "Electronics", ElectronicsImage),
            ("Lumen 27\" Monitor", "27-inch QHD IPS monitor with a 165 Hz refresh rate.", 8750m, 15, "Lumen", "Electronics", ElectronicsImage),
            ("Lumen Smart Bulb (2-pack)", "Dimmable colour LED bulbs you can control from your phone.", 699m, 120, "Lumen", "Electronics", ElectronicsImage),
            ("Pulse Fitness Watch", "Heart-rate, sleep and GPS tracking with a 10-day battery.", 3299m, 35, "Pulse", "Electronics", ElectronicsImage),
            ("Atlas Power Bank 20000 mAh", "Fast-charging power bank with USB-C in and out.", 1150m, 60, "Atlas", "Electronics", ElectronicsImage),

            ("Kairo Classic Cotton T-Shirt", "Soft 100% cotton crew-neck t-shirt.", 349m, 200, "Kairo", "Fashion", FashionImage),
            ("Kairo Slim Fit Jeans", "Stretch denim jeans with a slim fit.", 899m, 90, "Kairo", "Fashion", FashionImage),
            ("Verde Linen Shirt", "Breathable linen shirt for warm days.", 749m, 55, "Verde", "Fashion", FashionImage),
            ("Atlas Leather Backpack", "Genuine leather backpack with a padded laptop sleeve.", 2199m, 20, "Atlas", "Fashion", FashionImage),
            ("Pulse Everyday Sneakers", "Lightweight sneakers with a cushioned sole.", 1599m, 45, "Pulse", "Fashion", FashionImage),

            ("Verde Ceramic Cookware Set", "Five-piece non-stick ceramic cookware set.", 3450m, 12, "Verde", "Home & Kitchen", HomeImage),
            ("Lumen Desk Lamp", "Adjustable LED desk lamp with three colour temperatures.", 549m, 70, "Lumen", "Home & Kitchen", HomeImage),
            ("Atlas Stainless Steel Bottle", "Insulated bottle that keeps drinks cold for 24 hours.", 399m, 150, "Atlas", "Home & Kitchen", HomeImage),
            ("Nova Air Fryer 5L", "5-litre air fryer with eight cooking presets.", 2899m, 25, "Nova", "Home & Kitchen", HomeImage),
            ("Kairo Cotton Bed Sheet Set", "Queen-size 300-thread-count cotton sheet set.", 1249m, 40, "Kairo", "Home & Kitchen", HomeImage),

            ("Pulse Yoga Mat", "6 mm non-slip yoga mat with a carry strap.", 449m, 80, "Pulse", "Sports & Outdoors", SportsImage),
            // Out of stock on purpose, to show how the store handles it.
            ("Pulse Adjustable Dumbbells", "Pair of adjustable dumbbells, 2 to 20 kg each.", 4999m, 0, "Pulse", "Sports & Outdoors", SportsImage),
            ("Atlas 2-Person Tent", "Waterproof dome tent that sets up in five minutes.", 2650m, 18, "Atlas", "Sports & Outdoors", SportsImage),
            ("Verde Hiking Daypack 25L", "Lightweight daypack with a hydration sleeve.", 999m, 30, "Verde", "Sports & Outdoors", SportsImage),
        ];

        private static readonly DeliveryMethod[] DeliveryMethods =
        [
            new() { ShortName = "Express", Description = "Fastest delivery", DeliveryTime = "1-2 days", Cost = 100m },
            new() { ShortName = "Standard", Description = "Delivered to your door", DeliveryTime = "3-5 days", Cost = 50m },
            new() { ShortName = "Economy", Description = "Slower but cheaper", DeliveryTime = "5-10 days", Cost = 25m },
            new() { ShortName = "Pickup", Description = "Collect from our store", DeliveryTime = "Same day", Cost = 0m },
        ];

        public static async Task SeedAsync(AppDbContext context)
        {
            if (!await context.Brands.AnyAsync())
            {
                context.Brands.AddRange(BrandNames.Select(name => new Brand { Name = name }));
                await context.SaveChangesAsync();
            }

            if (!await context.Categories.AnyAsync())
            {
                context.Categories.AddRange(CategoryNames.Select(name => new Category { Name = name }));
                await context.SaveChangesAsync();
            }

            if (!await context.Products.AnyAsync())
            {
                var brandIds = await context.Brands.ToDictionaryAsync(b => b.Name, b => b.Id);
                var categoryIds = await context.Categories.ToDictionaryAsync(c => c.Name, c => c.Id);

                foreach (var p in Products)
                {
                    if (!brandIds.TryGetValue(p.Brand, out var brandId) || !categoryIds.TryGetValue(p.Category, out var categoryId))
                        continue;

                    context.Products.Add(new Product
                    {
                        Name = p.Name,
                        Description = p.Description,
                        Price = p.Price,
                        StockQuantity = p.Stock,
                        ImageUrl = p.Image,
                        BrandId = brandId,
                        CategoryId = categoryId,
                    });
                }
                await context.SaveChangesAsync();
            }

            if (!await context.DeliveryMethods.AnyAsync())
            {
                context.DeliveryMethods.AddRange(DeliveryMethods.Select(d => new DeliveryMethod
                {
                    ShortName = d.ShortName,
                    Description = d.Description,
                    DeliveryTime = d.DeliveryTime,
                    Cost = d.Cost,
                }));
                await context.SaveChangesAsync();
            }

            if (!await context.Coupons.AnyAsync())
            {
                context.Coupons.Add(new Coupon
                {
                    Code = "WELCOME10",
                    Description = "10% off your order",
                    DiscountType = DiscountType.Percentage,
                    Value = 10m,
                });
                await context.SaveChangesAsync();
            }
        }
    }
}
