using System.Net;
using System.Net.Http.Json;
using Otlob.Tests.Infrastructure;

namespace Otlob.Tests.Api
{
    public class CatalogTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        [Fact]
        public async Task Products_are_paged_with_absolute_image_urls()
        {
            var page = await GetJsonAsync(Anonymous(), "/api/products");

            Assert.Equal(1, page["pageIndex"]!.GetValue<int>());
            Assert.Equal(10, page["pageSize"]!.GetValue<int>());
            Assert.True(page["count"]!.GetValue<int>() >= 20);
            var data = page["data"]!.AsArray();
            Assert.Equal(10, data.Count);
            Assert.All(data, p =>
            {
                Assert.StartsWith("http://localhost/images/", p!["imageUrl"]!.GetValue<string>());
                Assert.False(string.IsNullOrEmpty(p["brand"]!.GetValue<string>()));
                Assert.False(string.IsNullOrEmpty(p["category"]!.GetValue<string>()));
            });
        }

        [Fact]
        public async Task Page_size_is_capped_at_50()
        {
            var page = await GetJsonAsync(Anonymous(), "/api/products?pageSize=500");
            Assert.Equal(50, page["pageSize"]!.GetValue<int>());
        }

        [Theory]
        [InlineData("priceAsc", true)]
        [InlineData("priceDesc", false)]
        public async Task Products_sort_by_price(string sort, bool ascending)
        {
            var prices = (await GetJsonAsync(Anonymous(), $"/api/products?sort={sort}&pageSize=50"))["data"]!.AsArray()
                         .Select(p => p!["price"]!.GetValue<decimal>()).ToList();

            var expected = ascending ? prices.Order().ToList() : prices.OrderDescending().ToList();
            Assert.Equal(expected, prices);
        }

        [Fact]
        public async Task Search_matches_name_and_description_case_insensitively()
        {
            var byName = await GetJsonAsync(Anonymous(), "/api/products?search=NOVA");
            Assert.True(byName["count"]!.GetValue<int>() > 0);
            Assert.All(byName["data"]!.AsArray(), p => Assert.Contains("nova", (p!["name"] + " " + p["description"]).ToLowerInvariant()));

            var byDescription = await GetJsonAsync(Anonymous(), "/api/products?search=noise%20cancelling");
            Assert.Contains(byDescription["data"]!.AsArray(), p => p!["name"]!.GetValue<string>() == "Nova Buds Pro");
        }

        [Fact]
        public async Task Filters_by_brand_category_and_price_range_with_matching_count()
        {
            var brands = await GetJsonAsync(Anonymous(), "/api/brands");
            var categories = await GetJsonAsync(Anonymous(), "/api/categories");
            var pulse = brands.AsArray().First(b => b!["name"]!.GetValue<string>() == "Pulse")!["id"]!.GetValue<int>();
            var sports = categories.AsArray().First(c => c!["name"]!.GetValue<string>() == "Sports & Outdoors")!["id"]!.GetValue<int>();

            var page = await GetJsonAsync(Anonymous(), $"/api/products?brandId={pulse}&categoryId={sports}&minPrice=400&maxPrice=1000");

            var data = page["data"]!.AsArray();
            Assert.Equal(page["count"]!.GetValue<int>(), data.Count);
            Assert.Contains(data, p => p!["name"]!.GetValue<string>() == "Pulse Yoga Mat");
            Assert.All(data, p =>
            {
                Assert.Equal(pulse, p!["brandId"]!.GetValue<int>());
                Assert.Equal(sports, p["categoryId"]!.GetValue<int>());
                Assert.InRange(p["price"]!.GetValue<decimal>(), 400m, 1000m);
            });
        }

        [Fact]
        public async Task Min_price_above_max_price_is_rejected()
        {
            var response = await Anonymous().GetAsync("/api/products?minPrice=500&maxPrice=100");
            await ExpectProblemAsync(response, HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task In_stock_filter_hides_sold_out_products()
        {
            var all = await GetJsonAsync(Anonymous(), "/api/products?search=Dumbbells");
            Assert.Contains(all["data"]!.AsArray(), p => !p!["inStock"]!.GetValue<bool>());

            var inStock = await GetJsonAsync(Anonymous(), "/api/products?search=Dumbbells&inStock=true");
            Assert.Equal(0, inStock["count"]!.GetValue<int>());
        }

        [Fact]
        public async Task Newest_sort_puts_a_new_product_first()
        {
            var created = await CreateProductAsync(stock: 5);
            var page = await GetJsonAsync(Anonymous(), "/api/products?sort=newest&pageSize=1");
            Assert.Equal(created["id"]!.GetValue<int>(), page["data"]![0]!["id"]!.GetValue<int>());
        }

        [Fact]
        public async Task Missing_product_returns_problem_details()
        {
            var problem = await ExpectProblemAsync(await Anonymous().GetAsync("/api/products/999999"), HttpStatusCode.NotFound);
            Assert.Contains("999999", problem["detail"]!.GetValue<string>());
        }

        [Fact]
        public async Task Catalog_cache_is_cleared_when_an_admin_changes_a_product()
        {
            var product = await CreateProductAsync(stock: 3, price: 100m);
            var id = product["id"]!.GetValue<int>();

            // Prime the cache, then change the price.
            Assert.Equal(100m, (await GetJsonAsync(Anonymous(), $"/api/products/{id}"))["price"]!.GetValue<decimal>());
            var admin = await AdminAsync();
            var update = await admin.PutAsJsonAsync($"/api/products/{id}", new
            {
                name = product["name"]!.GetValue<string>(),
                description = "Updated",
                price = 150m,
                imageUrl = "images/products/placeholder.svg",
                brandId = product["brandId"]!.GetValue<int>(),
                categoryId = product["categoryId"]!.GetValue<int>(),
                stockQuantity = 3,
            });
            await ExpectAsync(update, HttpStatusCode.OK);

            Assert.Equal(150m, (await GetJsonAsync(Anonymous(), $"/api/products/{id}"))["price"]!.GetValue<decimal>());
        }

        [Fact]
        public async Task Product_writes_require_the_admin_role()
        {
            var body = new { name = "x", description = "x", price = 1, imageUrl = "x", brandId = 1, categoryId = 1, stockQuantity = 1 };

            await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/products", body), HttpStatusCode.Unauthorized);

            var customer = await RegisterAsync();
            await ExpectProblemAsync(await customer.Client.PostAsJsonAsync("/api/products", body), HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Admin_validates_product_input()
        {
            var admin = await AdminAsync();
            var response = await admin.PostAsJsonAsync("/api/products", new { name = "x", description = "x", price = 0, imageUrl = "x", brandId = 99999, categoryId = 99999, stockQuantity = -1 });
            var problem = await ExpectProblemAsync(response, HttpStatusCode.BadRequest);
            Assert.NotNull(problem["errors"]!["Price"]);
            Assert.NotNull(problem["errors"]!["StockQuantity"]);
        }

        [Fact]
        public async Task Brands_and_categories_enforce_unique_names_and_in_use_rules()
        {
            var admin = await AdminAsync();
            await ExpectProblemAsync(await admin.PostAsJsonAsync("/api/brands", new { name = "Pulse" }), HttpStatusCode.Conflict);

            var pulse = (await GetJsonAsync(Anonymous(), "/api/brands")).AsArray().First(b => b!["name"]!.GetValue<string>() == "Pulse")!["id"]!.GetValue<int>();
            await ExpectProblemAsync(await admin.DeleteAsync($"/api/brands/{pulse}"), HttpStatusCode.Conflict);

            var created = await admin.PostAsJsonAsync("/api/categories", new { name = Unique("Category ") });
            await ExpectAsync(created, HttpStatusCode.Created);
            var categoryId = (await ReadAsync(created))["id"]!.GetValue<int>();

            var renamed = await admin.PutAsJsonAsync($"/api/categories/{categoryId}", new { name = Unique("Renamed ") });
            await ExpectAsync(renamed, HttpStatusCode.OK);

            // The cached list must show the change.
            Assert.Contains((await GetJsonAsync(Anonymous(), "/api/categories")).AsArray(), c => c!["id"]!.GetValue<int>() == categoryId && c["name"]!.GetValue<string>().StartsWith("Renamed"));

            await ExpectAsync(await admin.DeleteAsync($"/api/categories/{categoryId}"), HttpStatusCode.NoContent);
        }
    }
}
