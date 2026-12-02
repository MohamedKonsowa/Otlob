namespace Otlob.API.Mapping
{
    // Hand-written entity <-> DTO mapping (no AutoMapper dependency).
    public static class MappingExtensions
    {
        public static string ResolveImageUrl(this string path, string baseUrl)
        {
            if (string.IsNullOrWhiteSpace(path) || Uri.TryCreate(path, UriKind.Absolute, out _))
                return path;

            return $"{baseUrl.TrimEnd('/')}/{path.TrimStart('/')}";
        }

        // Catalog
        public static ProductDto ToDto(this Product product, string baseUrl) => new()
        {
            Id = product.Id,
            Name = product.Name,
            Description = product.Description,
            Price = product.Price,
            ImageUrl = product.ImageUrl.ResolveImageUrl(baseUrl),
            BrandId = product.BrandId,
            Brand = product.Brand?.Name ?? string.Empty,
            CategoryId = product.CategoryId,
            Category = product.Category?.Name ?? string.Empty,
            StockQuantity = product.StockQuantity,
            AverageRating = product.AverageRating,
            ReviewCount = product.ReviewCount,
            CreatedAt = product.CreatedAt,
            SoldQuantity = product.SoldQuantity,
            LastOrderedAt = product.LastOrderedAt,
            Images = product.Images
                            .OrderBy(i => i.Id)
                            .Select(i => new ProductImageDto
                            {
                                Id = i.Id,
                                Url = i.Url.ResolveImageUrl(baseUrl),
                                IsMain = i.Url == product.ImageUrl,
                            })
                            .ToList(),
        };

        public static void Apply(this ProductUpsertDto dto, Product product)
        {
            product.Name = dto.Name.Trim();
            product.Description = dto.Description.Trim();
            product.Price = dto.Price;
            product.ImageUrl = dto.ImageUrl.Trim();
            product.BrandId = dto.BrandId;
            product.CategoryId = dto.CategoryId;
            product.StockQuantity = dto.StockQuantity;
        }

        public static NamedItemDto ToDto(this Brand brand) => new() { Id = brand.Id, Name = brand.Name };

        public static NamedItemDto ToDto(this Category category) => new() { Id = category.Id, Name = category.Name };

        public static ReviewDto ToDto(this ProductReview review, string? currentUserId) => new()
        {
            Id = review.Id,
            ProductId = review.ProductId,
            DisplayName = review.DisplayName,
            Rating = review.Rating,
            Comment = review.Comment,
            CreatedAt = review.CreatedAt,
            UpdatedAt = review.UpdatedAt,
            IsMine = currentUserId is not null && review.UserId == currentUserId,
        };

        // Addresses
        public static AddressDto ToDto(this Address address) => new()
        {
            FirstName = address.FirstName,
            LastName = address.LastName,
            Street = address.Street,
            City = address.City,
            Country = address.Country,
        };

        public static void Apply(this AddressDto dto, Address address)
        {
            address.FirstName = dto.FirstName;
            address.LastName = dto.LastName;
            address.Street = dto.Street;
            address.City = dto.City;
            address.Country = dto.Country;
        }

        public static AddressDto ToDto(this OrderAddress address) => new()
        {
            FirstName = address.FirstName,
            LastName = address.LastName,
            Street = address.Street,
            City = address.City,
            Country = address.Country,
        };

        public static OrderAddress ToOrderAddress(this AddressDto dto) => new()
        {
            FirstName = dto.FirstName,
            LastName = dto.LastName,
            Street = dto.Street,
            City = dto.City,
            Country = dto.Country,
        };

        // Basket. stockByProductId comes from the current catalog.
        public static CustomerBasketDto ToDto(this CustomerBasket basket, string baseUrl, IReadOnlyDictionary<int, int>? stockByProductId = null) => new()
        {
            Id = basket.Id,
            Items = basket.Items.Select(i => new BasketItemDto
            {
                ProductId = i.ProductId,
                ProductName = i.ProductName,
                PictureUrl = i.PictureUrl.ResolveImageUrl(baseUrl),
                Brand = i.Brand,
                Category = i.Category,
                Price = i.Price,
                Quantity = i.Quantity,
                StockQuantity = stockByProductId?.GetValueOrDefault(i.ProductId) ?? 0,
            }).ToList(),
        };

        // Orders. forAdmin decides which cancel rule applies to CanCancel.
        public static OrderDto ToDto(this Order order, string baseUrl, bool forAdmin = false) => new()
        {
            Id = order.Id,
            BuyerEmail = order.BuyerEmail,
            OrderDate = order.OrderDate,
            UpdatedAt = order.UpdatedAt,
            Status = order.Status,
            ShipToAddress = order.ShippingAddress.ToDto(),
            DeliveryMethodId = order.DeliveryMethodId,
            DeliveryMethod = order.DeliveryMethod?.ShortName ?? string.Empty,
            ShippingPrice = order.ShippingPrice,
            Items = order.Items.Select(i => new OrderItemDto
            {
                ProductId = i.Product.ProductId,
                ProductName = i.Product.ProductName,
                PictureUrl = i.Product.PictureUrl.ResolveImageUrl(baseUrl),
                Price = i.Price,
                Quantity = i.Quantity,
            }).ToList(),
            Subtotal = order.Subtotal,
            CouponCode = order.CouponCode,
            Discount = order.Discount,
            Total = order.GetTotal(),
            PaymentMethod = order.PaymentMethod,
            PaidAt = order.PaidAt,
            CanCancel = forAdmin
                ? OrderStatusRules.CanBeCancelledByAdmin(order.Status)
                : OrderStatusRules.CanBeCancelledByCustomer(order.Status),
            AwaitingPayment = OrderStatusRules.AwaitsCardPayment(order),
        };

        public static DeliveryMethodDto ToDto(this DeliveryMethod deliveryMethod) => new()
        {
            Id = deliveryMethod.Id,
            ShortName = deliveryMethod.ShortName,
            Description = deliveryMethod.Description,
            DeliveryTime = deliveryMethod.DeliveryTime,
            Cost = deliveryMethod.Cost,
        };

        // Coupons
        public static CouponDto ToDto(this Coupon coupon) => new()
        {
            Id = coupon.Id,
            Code = coupon.Code,
            Description = coupon.Description,
            DiscountType = coupon.DiscountType,
            Value = coupon.Value,
            MinimumSubtotal = coupon.MinimumSubtotal,
            StartsAt = coupon.StartsAt,
            ExpiresAt = coupon.ExpiresAt,
            MaxUses = coupon.MaxUses,
            TimesUsed = coupon.TimesUsed,
            IsActive = coupon.IsActive,
        };

        public static void Apply(this CouponUpsertDto dto, Coupon coupon)
        {
            coupon.Code = Coupon.NormalizeCode(dto.Code);
            coupon.Description = dto.Description.Trim();
            coupon.DiscountType = dto.DiscountType!.Value;
            coupon.Value = dto.Value;
            coupon.MinimumSubtotal = dto.MinimumSubtotal;
            coupon.StartsAt = dto.StartsAt;
            coupon.ExpiresAt = dto.ExpiresAt;
            coupon.MaxUses = dto.MaxUses;
            coupon.IsActive = dto.IsActive;
        }
    }
}
