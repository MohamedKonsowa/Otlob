using System.Net;
using System.Net.Http.Json;
using Otlob.Tests.Infrastructure;

namespace Otlob.Tests.Api
{
    public class ReviewAndWishlistTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        // Buys the product (cash on delivery) and has the admin confirm the order, which makes the buyer eligible to review.
        private async Task<TestUser> BuyerOfAsync(int productId)
        {
            var buyer = await RegisterAsync();
            var order = await ReadAsync(await PlaceOrderAsync(buyer.Client, await CreateBasketAsync(buyer.Client, (productId, 1))));
            await ExpectAsync(await (await AdminAsync()).PutAsJsonAsync($"/api/admin/orders/{order["id"]}/status", new { status = "Confirmed" }), HttpStatusCode.OK);
            return buyer;
        }

        [Fact]
        public async Task Only_buyers_can_review()
        {
            var product = await CreateProductAsync(stock: 5);
            var productId = product["id"]!.GetValue<int>();

            var stranger = await RegisterAsync();
            var problem = await ExpectProblemAsync(await stranger.Client.PostAsJsonAsync($"/api/products/{productId}/reviews", new { rating = 5, comment = "Great" }), HttpStatusCode.BadRequest);
            Assert.Contains("after you've bought it", problem["detail"]!.GetValue<string>());

            // An order that's only pending doesn't count yet.
            var pendingBuyer = await RegisterAsync();
            await PlaceOrderAsync(pendingBuyer.Client, await CreateBasketAsync(pendingBuyer.Client, (productId, 1)));
            await ExpectProblemAsync(await pendingBuyer.Client.PostAsJsonAsync($"/api/products/{productId}/reviews", new { rating = 5 }), HttpStatusCode.BadRequest);

            await ExpectProblemAsync(await Anonymous().PostAsJsonAsync($"/api/products/{productId}/reviews", new { rating = 5 }), HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Reviews_update_the_product_rating()
        {
            var product = await CreateProductAsync(stock: 5);
            var productId = product["id"]!.GetValue<int>();
            var first = await BuyerOfAsync(productId);
            var second = await BuyerOfAsync(productId);

            // Prime the catalog cache so the test also checks that it's cleared.
            await GetJsonAsync(Anonymous(), $"/api/products/{productId}");

            await ExpectAsync(await first.Client.PostAsJsonAsync($"/api/products/{productId}/reviews", new { rating = 5, comment = "Love it" }), HttpStatusCode.OK);
            await ExpectAsync(await second.Client.PostAsJsonAsync($"/api/products/{productId}/reviews", new { rating = 2, comment = "Meh" }), HttpStatusCode.OK);

            var rated = await GetJsonAsync(Anonymous(), $"/api/products/{productId}");
            Assert.Equal(2, rated["reviewCount"]!.GetValue<int>());
            Assert.Equal(3.5, rated["averageRating"]!.GetValue<double>());

            // Posting again edits the existing review.
            await ExpectAsync(await second.Client.PostAsJsonAsync($"/api/products/{productId}/reviews", new { rating = 4, comment = "Grew on me" }), HttpStatusCode.OK);
            var reviews = await GetJsonAsync(second.Client, $"/api/products/{productId}/reviews");
            Assert.Equal(2, reviews["count"]!.GetValue<int>());
            var mine = reviews["data"]!.AsArray().Single(r => r!["isMine"]!.GetValue<bool>())!;
            Assert.Equal("Grew on me", mine["comment"]!.GetValue<string>());
            Assert.NotNull(mine["updatedAt"]);

            await ExpectAsync(await first.Client.DeleteAsync($"/api/products/{productId}/reviews/mine"), HttpStatusCode.NoContent);
            var afterDelete = await GetJsonAsync(Anonymous(), $"/api/products/{productId}");
            Assert.Equal(1, afterDelete["reviewCount"]!.GetValue<int>());
            Assert.Equal(4.0, afterDelete["averageRating"]!.GetValue<double>());

            // Admin moderation.
            var admin = await AdminAsync();
            await ExpectAsync(await admin.DeleteAsync($"/api/products/{productId}/reviews/{mine["id"]}"), HttpStatusCode.NoContent);
            Assert.Equal(0, (await GetJsonAsync(Anonymous(), $"/api/products/{productId}"))["reviewCount"]!.GetValue<int>());
        }

        [Fact]
        public async Task Ratings_must_be_between_one_and_five()
        {
            var product = await CreateProductAsync(stock: 5);
            var buyer = await BuyerOfAsync(product["id"]!.GetValue<int>());
            await ExpectProblemAsync(await buyer.Client.PostAsJsonAsync($"/api/products/{product["id"]}/reviews", new { rating = 6 }), HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Wishlist_add_list_remove()
        {
            var product = await CreateProductAsync(stock: 5);
            var productId = product["id"]!.GetValue<int>();
            var user = await RegisterAsync();

            await ExpectAsync(await user.Client.PutAsync($"/api/wishlist/{productId}", null), HttpStatusCode.NoContent);
            await ExpectAsync(await user.Client.PutAsync($"/api/wishlist/{productId}", null), HttpStatusCode.NoContent);

            var list = (await GetJsonAsync(user.Client, "/api/wishlist")).AsArray();
            Assert.Single(list);
            Assert.Equal(productId, list[0]!["id"]!.GetValue<int>());
            Assert.False(string.IsNullOrEmpty(list[0]!["brand"]!.GetValue<string>()));

            await ExpectAsync(await user.Client.DeleteAsync($"/api/wishlist/{productId}"), HttpStatusCode.NoContent);
            Assert.Empty((await GetJsonAsync(user.Client, "/api/wishlist")).AsArray());

            await ExpectProblemAsync(await user.Client.PutAsync("/api/wishlist/999999", null), HttpStatusCode.NotFound);
            await ExpectProblemAsync(await Anonymous().GetAsync("/api/wishlist"), HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Deleting_a_product_removes_it_from_wishlists()
        {
            var product = await CreateProductAsync(stock: 5);
            var user = await RegisterAsync();
            await user.Client.PutAsync($"/api/wishlist/{product["id"]}", null);

            await ExpectAsync(await (await AdminAsync()).DeleteAsync($"/api/products/{product["id"]}"), HttpStatusCode.NoContent);
            Assert.Empty((await GetJsonAsync(user.Client, "/api/wishlist")).AsArray());
        }
    }
}
