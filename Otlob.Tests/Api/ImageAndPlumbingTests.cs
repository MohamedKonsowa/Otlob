using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Otlob.Tests.Infrastructure;

namespace Otlob.Tests.Api
{
    public class ImageAndPlumbingTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        // A valid 1x1 PNG.
        private static readonly byte[] Png = Convert.FromBase64String("iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAYAAAAfFcSJAAAADUlEQVR42mNkYPhfDwAChwGA60e6kgAAAABJRU5ErkJggg==");

        private static MultipartFormDataContent FileForm(byte[] bytes, string fileName, string contentType)
        {
            var file = new ByteArrayContent(bytes);
            file.Headers.ContentType = new MediaTypeHeaderValue(contentType);
            return new MultipartFormDataContent { { file, "file", fileName } };
        }

        [Fact]
        public async Task Admin_uploads_and_manages_product_images()
        {
            var product = await CreateProductAsync(stock: 1);
            var id = product["id"]!.GetValue<int>();
            var admin = await AdminAsync();

            // The first upload replaces the placeholder as the main picture and is served under /uploads.
            var first = await admin.PostAsync($"/api/products/{id}/images", FileForm(Png, "photo.png", "image/png"));
            await ExpectAsync(first, HttpStatusCode.OK);
            var withOne = await ReadAsync(first);
            var firstUrl = withOne["imageUrl"]!.GetValue<string>();
            Assert.Contains("/uploads/products/", firstUrl);
            Assert.True(withOne["images"]![0]!["isMain"]!.GetValue<bool>());

            var served = await Anonymous().GetAsync(new Uri(firstUrl).PathAndQuery);
            await ExpectAsync(served, HttpStatusCode.OK);
            Assert.Equal(Png, await served.Content.ReadAsByteArrayAsync());

            // A second upload is added to the gallery; then made the main picture.
            var second = await ReadAsync(await admin.PostAsync($"/api/products/{id}/images", FileForm(Png, "other.png", "image/png")));
            Assert.Equal(firstUrl, second["imageUrl"]!.GetValue<string>());
            var secondImage = second["images"]!.AsArray().Single(i => !i!["isMain"]!.GetValue<bool>())!;

            var main = await ReadAsync(await admin.PutAsync($"/api/products/{id}/images/{secondImage["id"]}/main", null));
            Assert.Equal(secondImage["url"]!.GetValue<string>(), main["imageUrl"]!.GetValue<string>());

            // Deleting the main picture falls back to the remaining one and removes the file.
            var afterDelete = await ReadAsync(await admin.DeleteAsync($"/api/products/{id}/images/{secondImage["id"]}"));
            Assert.Equal(firstUrl, afterDelete["imageUrl"]!.GetValue<string>());
            await ExpectAsync(await Anonymous().GetAsync(new Uri(secondImage["url"]!.GetValue<string>()).PathAndQuery), HttpStatusCode.NotFound);

            // Deleting the product removes its files too.
            await ExpectAsync(await admin.DeleteAsync($"/api/products/{id}"), HttpStatusCode.NoContent);
            Assert.DoesNotContain(Directory.GetFiles(Path.Combine(Factory.UploadsPath, "products")), f => firstUrl.EndsWith(Path.GetFileName(f)));
        }

        [Fact]
        public async Task Non_images_are_rejected_whatever_they_claim_to_be()
        {
            var product = await CreateProductAsync(stock: 1);
            var admin = await AdminAsync();

            var fake = await admin.PostAsync($"/api/products/{product["id"]}/images", FileForm("<script>alert(1)</script>"u8.ToArray(), "evil.png", "image/png"));
            var problem = await ExpectProblemAsync(fake, HttpStatusCode.BadRequest);
            Assert.Contains("Only JPEG, PNG, GIF and WebP", problem["detail"]!.GetValue<string>());

            var customer = await RegisterAsync();
            await ExpectProblemAsync(await customer.Client.PostAsync($"/api/products/{product["id"]}/images", FileForm(Png, "photo.png", "image/png")), HttpStatusCode.Forbidden);
        }

        [Fact]
        public async Task Health_check_reports_healthy()
        {
            var response = await Anonymous().GetAsync("/health");
            await ExpectAsync(response, HttpStatusCode.OK);
            Assert.Equal("Healthy", await response.Content.ReadAsStringAsync());
        }

        [Fact]
        public async Task Unknown_routes_return_problem_details()
            => await ExpectProblemAsync(await Anonymous().GetAsync("/api/does-not-exist"), HttpStatusCode.NotFound);

        [Fact]
        public async Task Swagger_describes_bearer_auth()
        {
            var doc = await GetJsonAsync(Anonymous(), "/swagger/v1/swagger.json");
            Assert.NotNull(doc["components"]!["securitySchemes"]!["Bearer"]);
        }

        [Fact]
        public async Task Placeholder_images_are_served()
            => await ExpectAsync(await Anonymous().GetAsync("/images/products/electronics.svg"), HttpStatusCode.OK);

        [Theory]
        [InlineData("http://localhost:4200", true)]
        [InlineData("http://evil.example", false)]
        public async Task Cors_allows_only_configured_origins(string origin, bool allowed)
        {
            var request = new HttpRequestMessage(HttpMethod.Options, "/api/products");
            request.Headers.Add("Origin", origin);
            request.Headers.Add("Access-Control-Request-Method", "GET");

            var response = await Anonymous().SendAsync(request);

            Assert.Equal(allowed, response.Headers.TryGetValues("Access-Control-Allow-Origin", out var values) && values.Contains(origin));
        }
    }

    public class RateLimitedApiFactory : OtlobApiFactory
    {
        protected override int AuthPermitLimit => 3;
    }

    // Uses its own app (and database) with a low limit.
    public class RateLimitTests(RateLimitedApiFactory factory) : IClassFixture<RateLimitedApiFactory>
    {
        [Fact]
        public async Task Login_attempts_are_rate_limited()
        {
            var client = factory.CreateClient();
            var statuses = new List<HttpStatusCode>();
            HttpResponseMessage? last = null;
            for (var i = 0; i < 4; i++)
            {
                last = await client.PostAsJsonAsync("/api/account/login", new { email = "nobody@example.test", password = "x" });
                statuses.Add(last.StatusCode);
            }

            Assert.Equal([HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.Unauthorized, HttpStatusCode.TooManyRequests], statuses);
            Assert.Equal("application/problem+json", last!.Content.Headers.ContentType?.MediaType);
            Assert.True(last.Headers.RetryAfter is not null || last.Headers.Contains("Retry-After"));

            // Browsing isn't limited.
            Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/api/products")).StatusCode);
        }
    }
}
