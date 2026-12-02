using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json.Nodes;
using Otlob.Core.IServices;
using Otlob.Tests.Infrastructure;
using Stripe;

namespace Otlob.Tests.Api
{
    public class PaymentTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        private async Task<(TestUser Buyer, JsonNode Order, int ProductId)> PlaceCardOrderAsync(int quantity = 1)
        {
            var product = await CreateProductAsync(stock: 10, price: 123.45m);
            var productId = product["id"]!.GetValue<int>();
            var buyer = await RegisterAsync();
            var response = await PlaceOrderAsync(buyer.Client, await CreateBasketAsync(buyer.Client, (productId, quantity)), paymentMethod: "Card", deliveryMethod: "Standard");
            await ExpectAsync(response, HttpStatusCode.Created);
            return (buyer, await ReadAsync(response), productId);
        }

        private async Task<JsonNode> StartPaymentAsync(TestUser buyer, JsonNode order)
        {
            var response = await buyer.Client.PostAsync($"/api/payments/{order["id"]}", null);
            await ExpectAsync(response, HttpStatusCode.OK);
            return await ReadAsync(response);
        }

        // Sends a webhook signed the way Stripe signs it.
        private async Task<HttpResponseMessage> SendWebhookAsync(string type, string paymentIntentId, long amountReceived, string? secret = null)
        {
            var json = $$"""
                {
                  "id": "evt_{{Guid.NewGuid():N}}",
                  "object": "event",
                  "api_version": "2020-08-27",
                  "created": {{DateTimeOffset.UtcNow.ToUnixTimeSeconds()}},
                  "type": "{{type}}",
                  "livemode": false,
                  "pending_webhooks": 1,
                  "data": {
                    "object": {
                      "id": "{{paymentIntentId}}",
                      "object": "payment_intent",
                      "amount": {{amountReceived}},
                      "amount_received": {{amountReceived}},
                      "currency": "egp",
                      "status": "{{(type == "payment_intent.succeeded" ? "succeeded" : "requires_payment_method")}}"
                    }
                  }
                }
                """;

            var request = new HttpRequestMessage(HttpMethod.Post, "/api/payments/webhook")
            {
                Content = new StringContent(json, Encoding.UTF8, "application/json"),
            };
            request.Headers.Add("Stripe-Signature", EventUtility.GenerateSignatureHeader(json, secret ?? OtlobApiFactory.WebhookSecret, null));
            return await Anonymous().SendAsync(request);
        }

        private static long MinorUnits(JsonNode order) => (long)(order["total"]!.GetValue<decimal>() * 100);

        [Fact]
        public async Task Config_reports_card_payments()
        {
            var config = await GetJsonAsync(Anonymous(), "/api/payments/config");
            Assert.True(config["cardPaymentsEnabled"]!.GetValue<bool>());
            Assert.Equal("egp", config["currency"]!.GetValue<string>());
        }

        [Fact]
        public async Task Paying_a_card_order_marks_it_paid()
        {
            var (buyer, order, _) = await PlaceCardOrderAsync(quantity: 2);
            Assert.True(order["awaitingPayment"]!.GetValue<bool>());

            var payment = await StartPaymentAsync(buyer, order);
            var intentId = payment["paymentIntentId"]!.GetValue<string>();
            Assert.Equal(order["total"]!.GetValue<decimal>(), payment["amount"]!.GetValue<decimal>());
            Assert.EndsWith("_secret_test", payment["clientSecret"]!.GetValue<string>());
            Assert.Equal(MinorUnits(order), Factory.Payments.Intents[intentId]);

            // Asking again reuses the same intent.
            Assert.Equal(intentId, (await StartPaymentAsync(buyer, order))["paymentIntentId"]!.GetValue<string>());

            await ExpectAsync(await SendWebhookAsync("payment_intent.succeeded", intentId, MinorUnits(order)), HttpStatusCode.OK);
            // Stripe may deliver the same event twice.
            await ExpectAsync(await SendWebhookAsync("payment_intent.succeeded", intentId, MinorUnits(order)), HttpStatusCode.OK);

            var paid = await GetJsonAsync(buyer.Client, $"/api/orders/{order["id"]}");
            Assert.Equal("PaymentReceived", paid["status"]!.GetValue<string>());
            Assert.NotNull(paid["paidAt"]);
            Assert.False(paid["awaitingPayment"]!.GetValue<bool>());
            Assert.False(paid["canCancel"]!.GetValue<bool>());

            await ExpectProblemAsync(await buyer.Client.PostAsync($"/api/payments/{order["id"]}", null), HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task A_failed_payment_can_be_retried()
        {
            var (buyer, order, _) = await PlaceCardOrderAsync();
            var intentId = (await StartPaymentAsync(buyer, order))["paymentIntentId"]!.GetValue<string>();

            await ExpectAsync(await SendWebhookAsync("payment_intent.payment_failed", intentId, 0), HttpStatusCode.OK);
            Assert.Equal("PaymentFailed", (await GetJsonAsync(buyer.Client, $"/api/orders/{order["id"]}"))["status"]!.GetValue<string>());

            await StartPaymentAsync(buyer, order);
            await ExpectAsync(await SendWebhookAsync("payment_intent.succeeded", intentId, MinorUnits(order)), HttpStatusCode.OK);
            Assert.Equal("PaymentReceived", (await GetJsonAsync(buyer.Client, $"/api/orders/{order["id"]}"))["status"]!.GetValue<string>());
        }

        [Fact]
        public async Task Webhooks_with_a_bad_signature_or_wrong_amount_are_ignored()
        {
            var (buyer, order, _) = await PlaceCardOrderAsync();
            var intentId = (await StartPaymentAsync(buyer, order))["paymentIntentId"]!.GetValue<string>();

            await ExpectProblemAsync(await SendWebhookAsync("payment_intent.succeeded", intentId, MinorUnits(order), secret: "whsec_wrong"), HttpStatusCode.BadRequest);
            await ExpectAsync(await SendWebhookAsync("payment_intent.succeeded", intentId, MinorUnits(order) - 1), HttpStatusCode.OK);

            Assert.Equal("Pending", (await GetJsonAsync(buyer.Client, $"/api/orders/{order["id"]}"))["status"]!.GetValue<string>());
        }

        [Fact]
        public async Task Cancelling_a_paid_order_refunds_it()
        {
            var (buyer, order, productId) = await PlaceCardOrderAsync(quantity: 3);
            var intentId = (await StartPaymentAsync(buyer, order))["paymentIntentId"]!.GetValue<string>();
            await ExpectAsync(await SendWebhookAsync("payment_intent.succeeded", intentId, MinorUnits(order)), HttpStatusCode.OK);

            var admin = await AdminAsync();
            await ExpectAsync(await admin.PutAsJsonAsync($"/api/admin/orders/{order["id"]}/status", new { status = "Cancelled" }), HttpStatusCode.OK);

            Assert.Contains(intentId, Factory.Payments.Refunded);
            Assert.Equal(10, await GetStockAsync(productId));
        }

        [Fact]
        public async Task Unpaid_card_orders_expire_and_late_payments_are_refunded()
        {
            var (buyer, order, productId) = await PlaceCardOrderAsync(quantity: 2);
            var intentId = (await StartPaymentAsync(buyer, order))["paymentIntentId"]!.GetValue<string>();
            Assert.Equal(8, await GetStockAsync(productId));

            // What the background job does once the timeout has passed.
            var cancelled = await Factory.WithServiceAsync<IOrderService, int>(s => s.CancelUnpaidCardOrdersPlacedBeforeAsync(DateTimeOffset.UtcNow.AddMinutes(1)));
            Assert.True(cancelled >= 1);

            Assert.Equal("Cancelled", (await GetJsonAsync(buyer.Client, $"/api/orders/{order["id"]}"))["status"]!.GetValue<string>());
            Assert.Equal(10, await GetStockAsync(productId));
            Assert.Contains(intentId, Factory.Payments.Cancelled);

            // The customer manages to pay anyway: the money goes back.
            await ExpectAsync(await SendWebhookAsync("payment_intent.succeeded", intentId, MinorUnits(order)), HttpStatusCode.OK);
            Assert.Contains(intentId, Factory.Payments.Refunded);
            Assert.Equal("Cancelled", (await GetJsonAsync(buyer.Client, $"/api/orders/{order["id"]}"))["status"]!.GetValue<string>());
        }

        [Fact]
        public async Task Cash_orders_and_other_peoples_orders_cannot_be_paid_by_card()
        {
            var product = await CreateProductAsync(stock: 5);
            var buyer = await RegisterAsync();
            var cashOrder = await ReadAsync(await PlaceOrderAsync(buyer.Client, await CreateBasketAsync(buyer.Client, (product["id"]!.GetValue<int>(), 1))));
            await ExpectProblemAsync(await buyer.Client.PostAsync($"/api/payments/{cashOrder["id"]}", null), HttpStatusCode.BadRequest);

            var (_, cardOrder, _) = await PlaceCardOrderAsync();
            await ExpectProblemAsync(await buyer.Client.PostAsync($"/api/payments/{cardOrder["id"]}", null), HttpStatusCode.NotFound);
        }
    }
}
