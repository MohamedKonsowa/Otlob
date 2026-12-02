using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Nodes;
using System.Text.Json.Serialization;

namespace Otlob.Tests.Infrastructure
{
    [Collection(ApiCollection.Name)]
    public abstract class ApiTestBase(OtlobApiFactory factory)
    {
        public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
        {
            Converters = { new JsonStringEnumConverter() },
        };

        protected OtlobApiFactory Factory { get; } = factory;

        protected static string Unique(string prefix) => $"{prefix}{Guid.NewGuid():N}"[..Math.Min(prefix.Length + 12, prefix.Length + 32)];

        protected HttpClient Anonymous() => Factory.CreateClient();

        protected HttpClient WithToken(string token)
        {
            var client = Factory.CreateClient();
            client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
            return client;
        }

        // Registers a new customer and returns a client signed in as them.
        protected async Task<TestUser> RegisterAsync(string? password = null)
        {
            var email = $"{Unique("user")}@example.test";
            password ??= "Customer-Pass-1!";
            var response = await Anonymous().PostAsJsonAsync("/api/account/register", new { displayName = "Test Customer", email, password });
            await ExpectAsync(response, HttpStatusCode.OK);
            var body = await ReadAsync(response);
            return new TestUser(email, password, body["token"]!.GetValue<string>(), body["refreshToken"]!.GetValue<string>(), WithToken(body["token"]!.GetValue<string>()));
        }

        protected async Task<HttpClient> AdminAsync()
        {
            var response = await Anonymous().PostAsJsonAsync("/api/account/login", new { email = OtlobApiFactory.AdminEmail, password = OtlobApiFactory.AdminPassword });
            await ExpectAsync(response, HttpStatusCode.OK);
            return WithToken((await ReadAsync(response))["token"]!.GetValue<string>());
        }

        // Creates a product with the given stock (admin), in the first seeded brand and category.
        protected async Task<JsonNode> CreateProductAsync(int stock, decimal price = 100m, string? name = null)
        {
            var admin = await AdminAsync();
            var brandId = (await GetJsonAsync(Anonymous(), "/api/brands"))[0]!["id"]!.GetValue<int>();
            var categoryId = (await GetJsonAsync(Anonymous(), "/api/categories"))[0]!["id"]!.GetValue<int>();
            var response = await admin.PostAsJsonAsync("/api/products", new
            {
                name = name ?? Unique("Test product "),
                description = "Created by a test",
                price,
                imageUrl = "images/products/placeholder.svg",
                brandId,
                categoryId,
                stockQuantity = stock,
            });
            await ExpectAsync(response, HttpStatusCode.Created);
            return await ReadAsync(response);
        }

        protected async Task<int> GetStockAsync(int productId)
            => (await GetJsonAsync(Anonymous(), $"/api/products/{productId}"))["stockQuantity"]!.GetValue<int>();

        // Saves a basket with the given lines and returns its id.
        protected async Task<string> CreateBasketAsync(HttpClient client, params (int ProductId, int Quantity)[] lines)
        {
            var id = Guid.NewGuid().ToString();
            var response = await client.PostAsJsonAsync("/api/basket", new { id, items = lines.Select(l => new { productId = l.ProductId, quantity = l.Quantity }) });
            await ExpectAsync(response, HttpStatusCode.OK);
            return id;
        }

        protected static object Address => new { firstName = "Mona", lastName = "Ali", street = "1 Nile St", city = "Cairo", country = "Egypt" };

        protected async Task<int> GetDeliveryMethodIdAsync(string shortName)
            => (await GetJsonAsync(Anonymous(), "/api/orders/delivery-methods")).AsArray()
               .First(d => d!["shortName"]!.GetValue<string>() == shortName)!["id"]!.GetValue<int>();

        protected async Task<HttpResponseMessage> PlaceOrderAsync(HttpClient client, string basketId, string paymentMethod = "CashOnDelivery", string? couponCode = null, string deliveryMethod = "Standard")
            => await client.PostAsJsonAsync("/api/orders", new
            {
                basketId,
                deliveryMethodId = await GetDeliveryMethodIdAsync(deliveryMethod),
                shipToAddress = Address,
                paymentMethod,
                couponCode,
            });

        protected static async Task<JsonNode> GetJsonAsync(HttpClient client, string url)
        {
            var response = await client.GetAsync(url);
            await ExpectAsync(response, HttpStatusCode.OK);
            return await ReadAsync(response);
        }

        protected static async Task<JsonNode> ReadAsync(HttpResponseMessage response)
            => JsonNode.Parse(await response.Content.ReadAsStringAsync())!;

        // Asserts the status code and shows the response body when it doesn't match.
        protected static async Task ExpectAsync(HttpResponseMessage response, HttpStatusCode expected)
        {
            if (response.StatusCode != expected)
            {
                var body = await response.Content.ReadAsStringAsync();
                Assert.Fail($"{response.RequestMessage?.Method} {response.RequestMessage?.RequestUri?.PathAndQuery}: expected {(int)expected} {expected} but got {(int)response.StatusCode} {response.StatusCode}. Body: {body}");
            }
        }

        protected static async Task<JsonNode> ExpectProblemAsync(HttpResponseMessage response, HttpStatusCode expected)
        {
            await ExpectAsync(response, expected);
            Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
            return await ReadAsync(response);
        }
    }

    public record TestUser(string Email, string Password, string Token, string RefreshToken, HttpClient Client);
}
