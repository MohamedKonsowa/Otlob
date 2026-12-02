using System.Globalization;
using System.Net;
using EntityUpdateRequests;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Otlob.Core.Entities;
using Otlob.Core.Entities.Identity;
using Otlob.Tests.Infrastructure;

// How requests are applied (modes, retries, locking, SQL) is tested in the EntityUpdateRequests repository.
// These tests check Otlob's use of it: what orders queue, and that the results show up in the API.

namespace Otlob.Tests.Api
{
    public class EntityUpdateRequestTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        private const int MaxRetries = 5;

        private Task<string> UserIdAsync(string email)
            => Factory.WithServiceAsync<UserManager<AppUser>, string>(async users => (await users.FindByEmailAsync(email))!.Id);

        private async Task<List<EntityUpdateRequest>> RequestsForAsync(string entityName, object rowId)
        {
            var id = Convert.ToString(rowId, CultureInfo.InvariantCulture);
            List<EntityUpdateRequest> requests = [];
            await Factory.WithDbAsync(async db => requests = await db.EntitiesUpdateRequests.AsNoTracking()
                .Where(r => r.EntityName == entityName && r.EntityRowId == id).ToListAsync());
            return requests;
        }

        private async Task<EntityUpdateRequest> EnqueueAsync(EntityUpdateRequest request)
        {
            await Factory.WithDbAsync(async db =>
            {
                db.EntitiesUpdateRequests.Add(request);
                await db.SaveChangesAsync();
            });
            return request;
        }

        private async Task<EntityUpdateRequest> ReloadAsync(Guid id)
        {
            EntityUpdateRequest? request = null;
            await Factory.WithDbAsync(async db => request = await db.EntitiesUpdateRequests.AsNoTracking().SingleAsync(r => r.Id == id));
            return request!;
        }

        [Fact]
        public async Task Placing_an_order_queues_updates_that_the_processor_applies()
        {
            var product = await CreateProductAsync(stock: 10, price: 100m);
            var productId = product["id"]!.GetValue<int>();
            var buyer = await RegisterAsync();
            var userId = await UserIdAsync(buyer.Email);

            var order = await ReadAsync(await PlaceOrderAsync(buyer.Client, await CreateBasketAsync(buyer.Client, (productId, 3)), deliveryMethod: "Standard"));

            // Queued with the order, not applied yet.
            Assert.Single(await RequestsForAsync(nameof(Product), productId), r => !r.IsCompleted);
            Assert.Single(await RequestsForAsync(nameof(AppUser), userId), r => !r.IsCompleted);
            Assert.Equal(0, (await GetJsonAsync(Anonymous(), $"/api/products/{productId}"))["soldQuantity"]!.GetValue<int>());

            var result = await Factory.ProcessEntityUpdatesAsync();
            Assert.True(result.Completed >= 2);

            // Applied, and the cached catalog response was cleared.
            var updated = await GetJsonAsync(Anonymous(), $"/api/products/{productId}");
            Assert.Equal(3, updated["soldQuantity"]!.GetValue<int>());
            Assert.NotNull(updated["lastOrderedAt"]);

            var me = await GetJsonAsync(buyer.Client, "/api/account");
            Assert.Equal(1, me["ordersCount"]!.GetValue<int>());
            Assert.Equal(order["total"]!.GetValue<decimal>(), me["totalSpent"]!.GetValue<decimal>());
            Assert.NotNull(me["lastOrderDate"]);

            Assert.All(await RequestsForAsync(nameof(Product), productId), r => Assert.True(r.IsCompleted));
        }

        [Fact]
        public async Task Cancelling_an_order_reverses_the_counts()
        {
            var product = await CreateProductAsync(stock: 10, price: 100m);
            var productId = product["id"]!.GetValue<int>();
            var buyer = await RegisterAsync();
            var order = await ReadAsync(await PlaceOrderAsync(buyer.Client, await CreateBasketAsync(buyer.Client, (productId, 2))));
            await Factory.ProcessEntityUpdatesAsync();

            await ExpectAsync(await buyer.Client.PostAsync($"/api/orders/{order["id"]}/cancel", null), HttpStatusCode.OK);
            await Factory.ProcessEntityUpdatesAsync();

            var updated = await GetJsonAsync(Anonymous(), $"/api/products/{productId}");
            Assert.Equal(0, updated["soldQuantity"]!.GetValue<int>());
            Assert.NotNull(updated["lastOrderedAt"]);

            var me = await GetJsonAsync(buyer.Client, "/api/account");
            Assert.Equal(0, me["ordersCount"]!.GetValue<int>());
            Assert.Equal(0m, me["totalSpent"]!.GetValue<decimal>());
        }

        [Fact]
        public async Task A_failed_order_queues_nothing()
        {
            var plenty = await CreateProductAsync(stock: 10);
            var scarce = await CreateProductAsync(stock: 1);
            var buyer = await RegisterAsync();
            var basketId = await CreateBasketAsync(buyer.Client, (plenty["id"]!.GetValue<int>(), 1), (scarce["id"]!.GetValue<int>(), 1));

            // Someone else buys the last scarce unit first.
            var rival = await RegisterAsync();
            await ExpectAsync(await PlaceOrderAsync(rival.Client, await CreateBasketAsync(rival.Client, (scarce["id"]!.GetValue<int>(), 1))), HttpStatusCode.Created);

            await ExpectProblemAsync(await PlaceOrderAsync(buyer.Client, basketId), HttpStatusCode.BadRequest);

            // The rolled-back order took its requests with it.
            Assert.Empty(await RequestsForAsync(nameof(Product), plenty["id"]!.GetValue<int>()));
            Assert.Empty(await RequestsForAsync(nameof(AppUser), await UserIdAsync(buyer.Email)));
        }

        [Fact]
        public async Task Requests_that_can_never_succeed_are_given_up_on_at_once()
        {
            var product = await CreateProductAsync(stock: 1, price: 100m);
            var productId = product["id"]!.GetValue<int>();

            var unknownEntity = await EnqueueAsync(EntityUpdateRequest.For("Spaceship", 1, EntityPropertyUpdateRequest.Increment("Fuel", 1)));
            var notAllowed = await EnqueueAsync(EntityUpdateRequest.For(nameof(Product), productId, EntityPropertyUpdateRequest.Overwrite(nameof(Product.Price), 1m)));
            var badValue = await EnqueueAsync(EntityUpdateRequest.For(nameof(Product), productId, EntityPropertyUpdateRequest.Overwrite(nameof(Product.LastOrderedAt), "not a date")));

            await Factory.ProcessEntityUpdatesAsync();

            var reloaded = new[] { await ReloadAsync(unknownEntity.Id), await ReloadAsync(notAllowed.Id), await ReloadAsync(badValue.Id) };
            Assert.All(reloaded, r =>
            {
                Assert.False(r.IsCompleted);
                Assert.Equal(MaxRetries, r.RetryCount);
            });
            Assert.Contains("isn't a registered update target", reloaded[0].Notes);
            Assert.Contains("can't be changed by update requests", reloaded[1].Notes);
            Assert.Contains("isn't a valid DateTimeOffset", reloaded[2].Notes);

            // The allowlist protected the price.
            Assert.Equal(100m, (await GetJsonAsync(Anonymous(), $"/api/products/{productId}"))["price"]!.GetValue<decimal>());

            var admin = await AdminAsync();
            var failed = (await GetJsonAsync(admin, "/api/admin/entity-updates/failed?take=200")).AsArray();
            Assert.Contains(failed, f => f!["id"]!.GetValue<Guid>() == notAllowed.Id);

            await RemoveAsync(unknownEntity.Id, notAllowed.Id, badValue.Id);
        }

        [Fact]
        public async Task Errors_that_may_go_away_are_retried_then_given_up_on_and_can_be_requeued()
        {
            var product = await CreateProductAsync(stock: 1);
            var productId = product["id"]!.GetValue<int>();
            await EnqueueAsync(EntityUpdateRequest.For(nameof(Product), productId, EntityPropertyUpdateRequest.Increment(nameof(Product.SoldQuantity), 1)));

            // SoldQuantity is now 1, so adding int.MaxValue overflows in SQL Server: a database error, retried.
            var overflow = await EnqueueAsync(EntityUpdateRequest.For(nameof(Product), productId, EntityPropertyUpdateRequest.Increment(nameof(Product.SoldQuantity), int.MaxValue)));
            await Factory.ProcessEntityUpdatesAsync();

            var afterFirst = await ReloadAsync(overflow.Id);
            Assert.False(afterFirst.IsCompleted);
            Assert.Equal(1, afterFirst.RetryCount);
            Assert.False(string.IsNullOrEmpty(afterFirst.Notes));

            // Each round retries it once more, until MaxRetries.
            for (var i = 0; i < MaxRetries; i++)
                await Factory.ProcessEntityUpdatesAsync();
            Assert.Equal(MaxRetries, (await ReloadAsync(overflow.Id)).RetryCount);

            var admin = await AdminAsync();
            Assert.True((await GetJsonAsync(admin, "/api/admin/entity-updates"))["failed"]!.GetValue<int>() >= 1);

            var retried = await ReadAsync(await admin.PostAsync("/api/admin/entity-updates/retry-failed", null));
            Assert.True(retried["requeued"]!.GetValue<int>() >= 1);
            Assert.Equal(0, (await ReloadAsync(overflow.Id)).RetryCount);

            // The overflow would fail forever; take it out so other tests' processing doesn't keep retrying it.
            await RemoveAsync(overflow.Id);
            Assert.Equal(1, (await GetJsonAsync(Anonymous(), $"/api/products/{productId}"))["soldQuantity"]!.GetValue<int>());
        }

        [Fact]
        public async Task A_request_for_a_deleted_row_completes_with_a_note()
        {
            var product = await CreateProductAsync(stock: 1);
            var productId = product["id"]!.GetValue<int>();
            var request = await EnqueueAsync(EntityUpdateRequest.For(nameof(Product), productId, EntityPropertyUpdateRequest.Increment(nameof(Product.SoldQuantity), 1)));
            await ExpectAsync(await (await AdminAsync()).DeleteAsync($"/api/products/{productId}"), HttpStatusCode.NoContent);

            await Factory.ProcessEntityUpdatesAsync();

            var reloaded = await ReloadAsync(request.Id);
            Assert.True(reloaded.IsCompleted);
            Assert.Contains("no longer exists", reloaded.Notes);
        }

        [Fact]
        public async Task Processors_running_at_the_same_time_apply_each_request_once()
        {
            var product = await CreateProductAsync(stock: 1);
            var productId = product["id"]!.GetValue<int>();
            await Factory.WithDbAsync(async db =>
            {
                for (var i = 0; i < 40; i++)
                    db.EntitiesUpdateRequests.Add(EntityUpdateRequest.For(nameof(Product), productId, EntityPropertyUpdateRequest.Increment(nameof(Product.SoldQuantity), 1)));
                await db.SaveChangesAsync();
            });

            var results = await Task.WhenAll(Enumerable.Range(0, 4).Select(_ => Task.Run(Factory.ProcessEntityUpdatesAsync)));

            Assert.True(results.Sum(r => r.Completed) >= 40);
            Assert.Equal(40, (await GetJsonAsync(Anonymous(), $"/api/products/{productId}"))["soldQuantity"]!.GetValue<int>());
            Assert.All(await RequestsForAsync(nameof(Product), productId), r => Assert.True(r.IsCompleted));
        }

        [Fact]
        public async Task Best_selling_sort_uses_the_sold_quantity()
        {
            var tag = Unique("Seller");
            var popular = await CreateProductAsync(stock: 20, name: $"{tag} popular");
            var quiet = await CreateProductAsync(stock: 20, name: $"{tag} quiet");
            var buyer = await RegisterAsync();
            await PlaceOrderAsync(buyer.Client, await CreateBasketAsync(buyer.Client, (popular["id"]!.GetValue<int>(), 5), (quiet["id"]!.GetValue<int>(), 1)));
            await Factory.ProcessEntityUpdatesAsync();

            var page = await GetJsonAsync(Anonymous(), $"/api/products?sort=bestSelling&search={Uri.EscapeDataString(tag)}");
            Assert.Equal(new[] { popular["id"]!.GetValue<int>(), quiet["id"]!.GetValue<int>() }, page["data"]!.AsArray().Select(p => p!["id"]!.GetValue<int>()).ToArray());
        }

        [Fact]
        public async Task Admin_endpoints_require_the_admin_role()
        {
            var customer = await RegisterAsync();
            await ExpectProblemAsync(await customer.Client.GetAsync("/api/admin/entity-updates"), HttpStatusCode.Forbidden);

            var admin = await AdminAsync();
            var summary = await GetJsonAsync(admin, "/api/admin/entity-updates");
            Assert.Equal(MaxRetries, summary["maxRetries"]!.GetValue<int>());
            await ExpectAsync(await admin.PostAsync("/api/admin/entity-updates/process", null), HttpStatusCode.OK);
        }

        private Task RemoveAsync(params Guid[] ids)
            => Factory.WithDbAsync(db => db.EntitiesUpdateRequests.Where(r => ids.Contains(r.Id)).ExecuteDeleteAsync());
    }
}
