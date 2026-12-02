using System.Net;
using System.Net.Http.Json;
using Otlob.Tests.Infrastructure;

namespace Otlob.Tests.Api
{
    public class OrderTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        [Fact]
        public async Task Placing_an_order_takes_stock_and_empties_the_basket()
        {
            var product = await CreateProductAsync(stock: 10, price: 200m);
            var productId = product["id"]!.GetValue<int>();
            var user = await RegisterAsync();
            var basketId = await CreateBasketAsync(user.Client, (productId, 3));

            var response = await PlaceOrderAsync(user.Client, basketId, deliveryMethod: "Express");

            await ExpectAsync(response, HttpStatusCode.Created);
            var order = await ReadAsync(response);
            Assert.Equal("Pending", order["status"]!.GetValue<string>());
            Assert.Equal("CashOnDelivery", order["paymentMethod"]!.GetValue<string>());
            Assert.Equal(600m, order["subtotal"]!.GetValue<decimal>());
            Assert.Equal(100m, order["shippingPrice"]!.GetValue<decimal>());
            Assert.Equal(700m, order["total"]!.GetValue<decimal>());
            Assert.True(order["canCancel"]!.GetValue<bool>());
            Assert.Equal(user.Email, order["buyerEmail"]!.GetValue<string>());

            Assert.Equal(7, await GetStockAsync(productId));
            Assert.Empty((await GetJsonAsync(user.Client, $"/api/basket/{basketId}"))["items"]!.AsArray());

            var mine = await GetJsonAsync(user.Client, "/api/orders");
            Assert.Contains(mine.AsArray(), o => o!["id"]!.GetValue<int>() == order["id"]!.GetValue<int>());
            await GetJsonAsync(user.Client, $"/api/orders/{order["id"]}");
        }

        [Fact]
        public async Task A_coupon_takes_money_off()
        {
            var product = await CreateProductAsync(stock: 5, price: 500m);
            var user = await RegisterAsync();
            var basketId = await CreateBasketAsync(user.Client, (product["id"]!.GetValue<int>(), 2));

            var response = await PlaceOrderAsync(user.Client, basketId, couponCode: "welcome10", deliveryMethod: "Pickup");

            await ExpectAsync(response, HttpStatusCode.Created);
            var order = await ReadAsync(response);
            Assert.Equal("WELCOME10", order["couponCode"]!.GetValue<string>());
            Assert.Equal(100m, order["discount"]!.GetValue<decimal>());
            Assert.Equal(900m, order["total"]!.GetValue<decimal>());
        }

        [Fact]
        public async Task A_failed_order_changes_no_stock()
        {
            var plenty = await CreateProductAsync(stock: 10);
            var scarce = await CreateProductAsync(stock: 2);
            var user = await RegisterAsync();
            var basketId = await CreateBasketAsync(user.Client, (plenty["id"]!.GetValue<int>(), 4), (scarce["id"]!.GetValue<int>(), 2));

            // Someone else buys the scarce item first.
            var rival = await RegisterAsync();
            await ExpectAsync(await PlaceOrderAsync(rival.Client, await CreateBasketAsync(rival.Client, (scarce["id"]!.GetValue<int>(), 1))), HttpStatusCode.Created);

            var problem = await ExpectProblemAsync(await PlaceOrderAsync(user.Client, basketId), HttpStatusCode.BadRequest);
            Assert.Contains("Only 1", problem["detail"]!.GetValue<string>());

            // The whole order was rolled back, including the line that did have stock.
            Assert.Equal(10, await GetStockAsync(plenty["id"]!.GetValue<int>()));
            Assert.Equal(1, await GetStockAsync(scarce["id"]!.GetValue<int>()));
            Assert.Equal(2, (await GetJsonAsync(user.Client, $"/api/basket/{basketId}"))["items"]!.AsArray().Count);
        }

        [Fact]
        public async Task Two_buyers_cannot_both_get_the_last_unit()
        {
            var product = await CreateProductAsync(stock: 1);
            var productId = product["id"]!.GetValue<int>();
            var first = await RegisterAsync();
            var second = await RegisterAsync();
            var firstBasket = await CreateBasketAsync(first.Client, (productId, 1));
            var secondBasket = await CreateBasketAsync(second.Client, (productId, 1));

            var results = await Task.WhenAll(PlaceOrderAsync(first.Client, firstBasket), PlaceOrderAsync(second.Client, secondBasket));

            Assert.Single(results, r => r.StatusCode == HttpStatusCode.Created);
            Assert.Single(results, r => r.StatusCode == HttpStatusCode.BadRequest);
            Assert.Equal(0, await GetStockAsync(productId));
        }

        [Fact]
        public async Task Customers_can_cancel_a_pending_order_and_get_stock_and_coupon_back()
        {
            var admin = await AdminAsync();
            var code = Unique("ONCE").ToUpperInvariant();
            await ExpectAsync(await admin.PostAsJsonAsync("/api/admin/coupons", new { code, discountType = "FixedAmount", value = 10, maxUses = 1 }), HttpStatusCode.Created);

            var product = await CreateProductAsync(stock: 5, price: 100m);
            var productId = product["id"]!.GetValue<int>();
            var user = await RegisterAsync();
            var order = await ReadAsync(await PlaceOrderAsync(user.Client, await CreateBasketAsync(user.Client, (productId, 2)), couponCode: code));
            Assert.Equal(3, await GetStockAsync(productId));

            var cancelled = await user.Client.PostAsync($"/api/orders/{order["id"]}/cancel", null);
            await ExpectAsync(cancelled, HttpStatusCode.OK);
            Assert.Equal("Cancelled", (await ReadAsync(cancelled))["status"]!.GetValue<string>());
            Assert.Equal(5, await GetStockAsync(productId));

            // The single-use coupon can be used again.
            await ExpectAsync(await PlaceOrderAsync(user.Client, await CreateBasketAsync(user.Client, (productId, 1)), couponCode: code), HttpStatusCode.Created);

            // Cancelling twice isn't allowed.
            await ExpectProblemAsync(await user.Client.PostAsync($"/api/orders/{order["id"]}/cancel", null), HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Orders_are_private_to_the_buyer()
        {
            var product = await CreateProductAsync(stock: 5);
            var buyer = await RegisterAsync();
            var order = await ReadAsync(await PlaceOrderAsync(buyer.Client, await CreateBasketAsync(buyer.Client, (product["id"]!.GetValue<int>(), 1))));

            var other = await RegisterAsync();
            await ExpectProblemAsync(await other.Client.GetAsync($"/api/orders/{order["id"]}"), HttpStatusCode.NotFound);
            await ExpectProblemAsync(await other.Client.PostAsync($"/api/orders/{order["id"]}/cancel", null), HttpStatusCode.NotFound);
            Assert.Empty((await GetJsonAsync(other.Client, "/api/orders")).AsArray());
        }

        [Fact]
        public async Task Invalid_orders_are_rejected()
        {
            var product = await CreateProductAsync(stock: 5);
            var user = await RegisterAsync();
            var basketId = await CreateBasketAsync(user.Client, (product["id"]!.GetValue<int>(), 1));

            await ExpectProblemAsync(await PlaceOrderAsync(Anonymous(), basketId), HttpStatusCode.Unauthorized);

            var badDelivery = await user.Client.PostAsJsonAsync("/api/orders", new { basketId, deliveryMethodId = 99999, shipToAddress = Address });
            await ExpectProblemAsync(badDelivery, HttpStatusCode.BadRequest);

            await ExpectProblemAsync(await PlaceOrderAsync(user.Client, "no-such-basket"), HttpStatusCode.NotFound);
            await ExpectProblemAsync(await PlaceOrderAsync(user.Client, basketId, couponCode: "NOPE"), HttpStatusCode.BadRequest);

            // Another user's basket can't be ordered.
            var other = await RegisterAsync();
            await ExpectProblemAsync(await PlaceOrderAsync(other.Client, basketId), HttpStatusCode.NotFound);
        }

        [Fact]
        public async Task Card_orders_are_refused_when_card_payments_are_off()
        {
            var product = await CreateProductAsync(stock: 5);
            var user = await RegisterAsync();
            var basketId = await CreateBasketAsync(user.Client, (product["id"]!.GetValue<int>(), 1));

            Factory.Payments.IsEnabled = false;
            try
            {
                var problem = await ExpectProblemAsync(await PlaceOrderAsync(user.Client, basketId, paymentMethod: "Card"), HttpStatusCode.BadRequest);
                Assert.Contains("Card payments are not available", problem["detail"]!.GetValue<string>());
            }
            finally
            {
                Factory.Payments.IsEnabled = true;
            }
        }

        [Fact]
        public async Task Delivery_methods_are_public_and_cheapest_first()
        {
            var methods = (await GetJsonAsync(Anonymous(), "/api/orders/delivery-methods")).AsArray();
            Assert.Equal(4, methods.Count);
            Assert.Equal(0m, methods[0]!["cost"]!.GetValue<decimal>());
        }
    }
}
