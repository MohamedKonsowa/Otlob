using System.Net;
using System.Net.Http.Json;
using Otlob.Tests.Infrastructure;

namespace Otlob.Tests.Api
{
    public class CouponTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        private async Task<string> CreateCouponAsync(string discountType = "Percentage", decimal value = 20m, decimal? minimumSubtotal = null, int? maxUses = null, DateTimeOffset? expiresAt = null)
        {
            var code = Unique("SAVE").ToUpperInvariant();
            var response = await (await AdminAsync()).PostAsJsonAsync("/api/admin/coupons", new { code, description = "Test coupon", discountType, value, minimumSubtotal, maxUses, expiresAt });
            await ExpectAsync(response, HttpStatusCode.Created);
            return code;
        }

        [Fact]
        public async Task Quote_shows_the_discount_for_the_basket()
        {
            var code = await CreateCouponAsync(value: 20m);
            var product = await CreateProductAsync(stock: 5, price: 250m);
            var basketId = await CreateBasketAsync(Anonymous(), (product["id"]!.GetValue<int>(), 2));

            var response = await Anonymous().PostAsJsonAsync("/api/coupons/quote", new { code = code.ToLowerInvariant(), basketId });
            await ExpectAsync(response, HttpStatusCode.OK);
            var quote = await ReadAsync(response);
            Assert.Equal(500m, quote["subtotal"]!.GetValue<decimal>());
            Assert.Equal(100m, quote["discount"]!.GetValue<decimal>());
            Assert.Equal(400m, quote["subtotalAfterDiscount"]!.GetValue<decimal>());
        }

        [Fact]
        public async Task Fixed_discounts_never_exceed_the_subtotal()
        {
            var code = await CreateCouponAsync(discountType: "FixedAmount", value: 1000m);
            var product = await CreateProductAsync(stock: 5, price: 300m);
            var basketId = await CreateBasketAsync(Anonymous(), (product["id"]!.GetValue<int>(), 1));

            var quote = await ReadAsync(await Anonymous().PostAsJsonAsync("/api/coupons/quote", new { code, basketId }));
            Assert.Equal(300m, quote["discount"]!.GetValue<decimal>());
        }

        [Fact]
        public async Task Invalid_coupons_are_explained()
        {
            var product = await CreateProductAsync(stock: 5, price: 100m);
            var basketId = await CreateBasketAsync(Anonymous(), (product["id"]!.GetValue<int>(), 1));

            async Task<string> QuoteError(string code) =>
                (await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/coupons/quote", new { code, basketId }), HttpStatusCode.BadRequest))["detail"]!.GetValue<string>();

            Assert.Contains("does not exist", await QuoteError("NOPE-NOPE"));
            Assert.Contains("at least 500", await QuoteError(await CreateCouponAsync(minimumSubtotal: 500m)));
            Assert.Contains("expired", await QuoteError(await CreateCouponAsync(expiresAt: DateTimeOffset.UtcNow.AddDays(-1))));
        }

        [Fact]
        public async Task Limited_coupons_run_out()
        {
            var code = await CreateCouponAsync(maxUses: 1);
            var product = await CreateProductAsync(stock: 5);
            var user = await RegisterAsync();

            await ExpectAsync(await PlaceOrderAsync(user.Client, await CreateBasketAsync(user.Client, (product["id"]!.GetValue<int>(), 1)), couponCode: code), HttpStatusCode.Created);

            var problem = await ExpectProblemAsync(await PlaceOrderAsync(user.Client, await CreateBasketAsync(user.Client, (product["id"]!.GetValue<int>(), 1)), couponCode: code), HttpStatusCode.BadRequest);
            Assert.Contains("fully used", problem["detail"]!.GetValue<string>());

            var coupons = await GetJsonAsync(await AdminAsync(), "/api/admin/coupons");
            Assert.Equal(1, coupons.AsArray().Single(c => c!["code"]!.GetValue<string>() == code)!["timesUsed"]!.GetValue<int>());
        }

        [Fact]
        public async Task Admin_manages_coupons_with_validation()
        {
            var admin = await AdminAsync();

            await ExpectProblemAsync(await admin.PostAsJsonAsync("/api/admin/coupons", new { code = "WELCOME10", discountType = "Percentage", value = 5 }), HttpStatusCode.Conflict);

            var tooMuch = await ExpectProblemAsync(await admin.PostAsJsonAsync("/api/admin/coupons", new { code = Unique("PCT"), discountType = "Percentage", value = 150 }), HttpStatusCode.BadRequest);
            Assert.NotNull(tooMuch["errors"]!["Value"]);

            var badCode = await ExpectProblemAsync(await admin.PostAsJsonAsync("/api/admin/coupons", new { code = "no spaces!", discountType = "Percentage", value = 5 }), HttpStatusCode.BadRequest);
            Assert.NotNull(badCode["errors"]!["Code"]);

            var code = await CreateCouponAsync();
            var id = (await GetJsonAsync(admin, "/api/admin/coupons")).AsArray().Single(c => c!["code"]!.GetValue<string>() == code)!["id"]!.GetValue<int>();

            var updated = await admin.PutAsJsonAsync($"/api/admin/coupons/{id}", new { code, discountType = "FixedAmount", value = 50, isActive = false });
            await ExpectAsync(updated, HttpStatusCode.OK);
            Assert.False((await ReadAsync(updated))["isActive"]!.GetValue<bool>());

            await ExpectAsync(await admin.DeleteAsync($"/api/admin/coupons/{id}"), HttpStatusCode.NoContent);
            await ExpectProblemAsync(await admin.GetAsync($"/api/admin/coupons/{id}"), HttpStatusCode.NotFound);

            var customer = await RegisterAsync();
            await ExpectProblemAsync(await customer.Client.GetAsync("/api/admin/coupons"), HttpStatusCode.Forbidden);
        }
    }
}
