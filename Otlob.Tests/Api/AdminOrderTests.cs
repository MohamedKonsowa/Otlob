using System.Net;
using System.Net.Http.Json;
using System.Text.Json.Nodes;
using Otlob.Tests.Infrastructure;

namespace Otlob.Tests.Api
{
    public class AdminOrderTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        private async Task<(TestUser Buyer, JsonNode Order, int ProductId)> PlaceCashOrderAsync(int quantity = 1)
        {
            var product = await CreateProductAsync(stock: 10);
            var productId = product["id"]!.GetValue<int>();
            var buyer = await RegisterAsync();
            var response = await PlaceOrderAsync(buyer.Client, await CreateBasketAsync(buyer.Client, (productId, quantity)));
            await ExpectAsync(response, HttpStatusCode.Created);
            return (buyer, await ReadAsync(response), productId);
        }

        private static Task<HttpResponseMessage> SetStatusAsync(HttpClient admin, JsonNode order, string status)
            => admin.PutAsJsonAsync($"/api/admin/orders/{order["id"]}/status", new { status });

        [Fact]
        public async Task Cash_order_moves_through_fulfilment()
        {
            var (buyer, order, _) = await PlaceCashOrderAsync();
            var admin = await AdminAsync();

            foreach (var status in new[] { "Confirmed", "Shipped", "Delivered" })
            {
                var response = await SetStatusAsync(admin, order, status);
                await ExpectAsync(response, HttpStatusCode.OK);
                Assert.Equal(status, (await ReadAsync(response))["status"]!.GetValue<string>());
            }

            var seenByBuyer = await GetJsonAsync(buyer.Client, $"/api/orders/{order["id"]}");
            Assert.Equal("Delivered", seenByBuyer["status"]!.GetValue<string>());
            Assert.False(seenByBuyer["canCancel"]!.GetValue<bool>());
        }

        [Fact]
        public async Task Skipping_steps_is_rejected()
        {
            var (_, order, _) = await PlaceCashOrderAsync();
            var admin = await AdminAsync();

            await ExpectProblemAsync(await SetStatusAsync(admin, order, "Delivered"), HttpStatusCode.BadRequest);
            await ExpectProblemAsync(await SetStatusAsync(admin, order, "PaymentReceived"), HttpStatusCode.BadRequest);
            await ExpectProblemAsync(await admin.PutAsJsonAsync($"/api/admin/orders/{order["id"]}/status", new { }), HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Unpaid_card_orders_cannot_be_confirmed()
        {
            var product = await CreateProductAsync(stock: 5);
            var buyer = await RegisterAsync();
            var order = await ReadAsync(await PlaceOrderAsync(buyer.Client, await CreateBasketAsync(buyer.Client, (product["id"]!.GetValue<int>(), 1)), paymentMethod: "Card"));

            var problem = await ExpectProblemAsync(await SetStatusAsync(await AdminAsync(), order, "Confirmed"), HttpStatusCode.BadRequest);
            Assert.Contains("confirmed by payment", problem["detail"]!.GetValue<string>());
        }

        [Fact]
        public async Task Admin_can_cancel_a_confirmed_order_but_the_customer_cannot()
        {
            var (buyer, order, productId) = await PlaceCashOrderAsync(quantity: 4);
            var admin = await AdminAsync();
            await ExpectAsync(await SetStatusAsync(admin, order, "Confirmed"), HttpStatusCode.OK);
            Assert.Equal(6, await GetStockAsync(productId));

            await ExpectProblemAsync(await buyer.Client.PostAsync($"/api/orders/{order["id"]}/cancel", null), HttpStatusCode.BadRequest);

            await ExpectAsync(await SetStatusAsync(admin, order, "Cancelled"), HttpStatusCode.OK);
            Assert.Equal(10, await GetStockAsync(productId));
        }

        [Fact]
        public async Task Admin_lists_orders_by_status_and_buyer()
        {
            var (buyer, order, _) = await PlaceCashOrderAsync();
            var admin = await AdminAsync();

            var byBuyer = await GetJsonAsync(admin, $"/api/admin/orders?search={Uri.EscapeDataString(buyer.Email)}");
            Assert.Equal(1, byBuyer["count"]!.GetValue<int>());
            Assert.Equal(order["id"]!.GetValue<int>(), byBuyer["data"]![0]!["id"]!.GetValue<int>());

            var byNumber = await GetJsonAsync(admin, $"/api/admin/orders?search=%23{order["id"]}");
            Assert.Contains(byNumber["data"]!.AsArray(), o => o!["id"]!.GetValue<int>() == order["id"]!.GetValue<int>());

            var pending = await GetJsonAsync(admin, "/api/admin/orders?status=Pending&pageSize=50");
            Assert.All(pending["data"]!.AsArray(), o => Assert.Equal("Pending", o!["status"]!.GetValue<string>()));

            await GetJsonAsync(admin, $"/api/admin/orders/{order["id"]}");
        }

        [Fact]
        public async Task Order_admin_requires_the_admin_role()
        {
            var customer = await RegisterAsync();
            await ExpectProblemAsync(await customer.Client.GetAsync("/api/admin/orders"), HttpStatusCode.Forbidden);
            await ExpectProblemAsync(await Anonymous().GetAsync("/api/admin/orders"), HttpStatusCode.Unauthorized);
        }
    }
}
