using System.Net;
using System.Net.Http.Json;
using Otlob.Tests.Infrastructure;

namespace Otlob.Tests.Api
{
    public class BasketTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        [Fact]
        public async Task Unknown_basket_is_returned_empty()
        {
            var basket = await GetJsonAsync(Anonymous(), "/api/basket/some-new-id");
            Assert.Equal("some-new-id", basket["id"]!.GetValue<string>());
            Assert.Empty(basket["items"]!.AsArray());
        }

        [Fact]
        public async Task Saving_merges_duplicate_lines_and_uses_catalog_details()
        {
            var product = await CreateProductAsync(stock: 10, price: 250m);
            var other = await CreateProductAsync(stock: 10, price: 40m);
            var id = Guid.NewGuid().ToString();

            var response = await Anonymous().PostAsJsonAsync("/api/basket", new
            {
                id,
                items = new object[]
                {
                    new { productId = product["id"]!.GetValue<int>(), quantity = 2, price = 0.01, productName = "hacked" },
                    new { productId = other["id"]!.GetValue<int>(), quantity = 1 },
                    new { productId = product["id"]!.GetValue<int>(), quantity = 1 },
                },
            });

            await ExpectAsync(response, HttpStatusCode.OK);
            var basket = await ReadAsync(response);
            var line = basket["items"]!.AsArray().Single(i => i!["productId"]!.GetValue<int>() == product["id"]!.GetValue<int>())!;
            Assert.Equal(2, basket["items"]!.AsArray().Count);
            Assert.Equal(3, line["quantity"]!.GetValue<int>());
            Assert.Equal(250m, line["price"]!.GetValue<decimal>());
            Assert.Equal(product["name"]!.GetValue<string>(), line["productName"]!.GetValue<string>());
            Assert.Equal(10, line["stockQuantity"]!.GetValue<int>());
            Assert.Equal(250m * 3 + 40m, basket["subtotal"]!.GetValue<decimal>());
        }

        [Fact]
        public async Task Quantities_are_checked_against_stock()
        {
            var product = await CreateProductAsync(stock: 2);
            var soldOut = await CreateProductAsync(stock: 0);
            var id = Guid.NewGuid().ToString();
            var client = Anonymous();

            var tooMany = await ExpectProblemAsync(await client.PostAsJsonAsync("/api/basket", new { id, items = new[] { new { productId = product["id"]!.GetValue<int>(), quantity = 3 } } }), HttpStatusCode.BadRequest);
            Assert.Contains("Only 2", tooMany["errors"]!["Items"]![0]!.GetValue<string>());

            var none = await ExpectProblemAsync(await client.PostAsJsonAsync("/api/basket", new { id, items = new[] { new { productId = soldOut["id"]!.GetValue<int>(), quantity = 1 } } }), HttpStatusCode.BadRequest);
            Assert.Contains("out of stock", none["errors"]!["Items"]![0]!.GetValue<string>());

            await ExpectProblemAsync(await client.PostAsJsonAsync("/api/basket", new { id, items = new[] { new { productId = 999999, quantity = 1 } } }), HttpStatusCode.BadRequest);
            await ExpectProblemAsync(await client.PostAsJsonAsync("/api/basket", new { id, items = new[] { new { productId = product["id"]!.GetValue<int>(), quantity = 0 } } }), HttpStatusCode.BadRequest);

            // Nothing was saved by the failed attempts.
            Assert.Empty((await GetJsonAsync(client, $"/api/basket/{id}"))["items"]!.AsArray());
        }

        [Fact]
        public async Task Basket_shows_current_prices()
        {
            var product = await CreateProductAsync(stock: 5, price: 100m);
            var basketId = await CreateBasketAsync(Anonymous(), (product["id"]!.GetValue<int>(), 1));

            var admin = await AdminAsync();
            await ExpectAsync(await admin.PutAsJsonAsync($"/api/products/{product["id"]}", new
            {
                name = product["name"]!.GetValue<string>(),
                description = "x",
                price = 80m,
                imageUrl = "images/products/placeholder.svg",
                brandId = product["brandId"]!.GetValue<int>(),
                categoryId = product["categoryId"]!.GetValue<int>(),
                stockQuantity = 5,
            }), HttpStatusCode.OK);

            var basket = await GetJsonAsync(Anonymous(), $"/api/basket/{basketId}");
            Assert.Equal(80m, basket["items"]![0]!["price"]!.GetValue<decimal>());
        }

        [Fact]
        public async Task A_signed_in_users_basket_is_private()
        {
            var product = await CreateProductAsync(stock: 5);
            var owner = await RegisterAsync();
            var basketId = await CreateBasketAsync(owner.Client, (product["id"]!.GetValue<int>(), 1));

            await ExpectProblemAsync(await Anonymous().GetAsync($"/api/basket/{basketId}"), HttpStatusCode.NotFound);

            var other = await RegisterAsync();
            await ExpectProblemAsync(await other.Client.PostAsJsonAsync("/api/basket", new { id = basketId, items = Array.Empty<object>() }), HttpStatusCode.NotFound);
            await ExpectProblemAsync(await other.Client.DeleteAsync($"/api/basket/{basketId}"), HttpStatusCode.NotFound);

            Assert.Single((await GetJsonAsync(owner.Client, $"/api/basket/{basketId}"))["items"]!.AsArray());
        }

        [Fact]
        public async Task Signing_in_merges_the_anonymous_basket_into_the_users_basket()
        {
            var shared = await CreateProductAsync(stock: 5);
            var onlyAnonymous = await CreateProductAsync(stock: 5);
            var user = await RegisterAsync();

            var userBasketId = await CreateBasketAsync(user.Client, (shared["id"]!.GetValue<int>(), 2));
            var anonymousBasketId = await CreateBasketAsync(Anonymous(), (shared["id"]!.GetValue<int>(), 4), (onlyAnonymous["id"]!.GetValue<int>(), 1));

            var response = await user.Client.PostAsJsonAsync("/api/basket/merge", new { basketId = anonymousBasketId });
            await ExpectAsync(response, HttpStatusCode.OK);
            var merged = await ReadAsync(response);

            Assert.Equal(userBasketId, merged["id"]!.GetValue<string>());
            var items = merged["items"]!.AsArray();
            Assert.Equal(2, items.Count);
            // 2 + 4 = 6, capped to the 5 in stock.
            Assert.Equal(5, items.Single(i => i!["productId"]!.GetValue<int>() == shared["id"]!.GetValue<int>())!["quantity"]!.GetValue<int>());

            // The anonymous basket was folded in and removed.
            Assert.Empty((await GetJsonAsync(Anonymous(), $"/api/basket/{anonymousBasketId}"))["items"]!.AsArray());
        }

        [Fact]
        public async Task Merging_without_any_basket_returns_an_empty_one()
        {
            var user = await RegisterAsync();
            var response = await user.Client.PostAsJsonAsync("/api/basket/merge", new { basketId = (string?)null });
            await ExpectAsync(response, HttpStatusCode.OK);
            var basket = await ReadAsync(response);
            Assert.False(string.IsNullOrEmpty(basket["id"]!.GetValue<string>()));
            Assert.Empty(basket["items"]!.AsArray());
        }
    }
}
