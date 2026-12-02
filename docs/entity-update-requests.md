# Entity update requests in Otlob

Otlob keeps a few cached statistics up to date with **entity update requests**. When an order is placed or cancelled, Otlob queues small "change this column" requests in the same transaction as the order. A background worker applies them a few seconds later. This keeps the order itself fast and independent of the statistics.

The mechanism is a reusable library in its own repository, `D:\Projects\EntityUpdateRequests`. Its README explains how it works in detail: update modes, how requests are claimed and applied, retries, and options. This page covers only how Otlob uses it.

| Package | Referenced by | Used for |
| --- | --- | --- |
| `EntityUpdateRequests` | `Otlob.Core` (and so every layer) | Building requests (`EntityUpdateRequest.For<Product>(id).Increment(...)`) and the `IEntityUpdateRequestQueue` interface. |
| `EntityUpdateRequests.EntityFrameworkCore` | `Otlob.Repository` | The `EntitiesUpdateRequests` table mapping, the processor, the background worker, and registration. |

Both come from the local NuGet folder `D:\NuGet\local` (registered on this machine as the `LocalPackages` source). Any build of Otlob needs them, including CI and Docker, so they must be on a feed that build can reach. See [Updating the library](#updating-the-library).

## What Otlob keeps up to date

| When | Target | Change |
| --- | --- | --- |
| An order is placed | each ordered `Product` | `SoldQuantity` += quantity, `LastOrderedAt` = latest |
| An order is placed | the buyer (`AppUser`, in the Identity context) | `OrdersCount` += 1, `TotalSpent` += order total, `LastOrderDate` = latest |
| An order is cancelled (by the customer, an admin, or the unpaid-order expiry) | each ordered `Product` | `SoldQuantity` -= quantity |
| An order is cancelled | the buyer | `OrdersCount` -= 1, `TotalSpent` -= order total |

These values power the **Best selling** sort (`GET /api/products?sort=bestSelling`), the "Sold" column in the admin product list, and the order stats on the customer's account page (`GET /api/account`). They lag new orders by up to `EntityUpdates:PollInterval` (5 seconds).

Stock is **not** handled this way: it has to be exact when an order is placed, so `OrderService` takes it with a conditional `UPDATE` inside the order's transaction.

## Where it's wired up

- **Table**: `AppDbContext.OnModelCreating` calls `modelBuilder.AddEntityUpdateRequests()`. The migrations `AddEntityUpdateRequests` and `UseEntityUpdateRequestsPackage` create it. `AddEntityUpdateRequests` also backfilled the statistics from orders that existed before.
- **Which columns requests may change**: `Otlob.API/Helpers/ServicesHandler.cs`. Anything not listed there is refused.

  ```csharp
  services.AddEntityUpdateRequests<AppDbContext>(updates => updates
      .BindConfiguration("EntityUpdates")
      .AddTarget<Product>(p => p.SoldQuantity, p => p.LastOrderedAt)
      .AddTarget<AppUser, IdentityContext>(u => u.OrdersCount, u => u.TotalSpent, u => u.LastOrderDate)
      .AddAppliedHandler<CatalogCacheOnEntityUpdates>());
  ```

- **What an order queues**: `Otlob.Service/Services/OrderStatsUpdateRequests.cs`. `OrderService` adds those requests through `IEntityUpdateRequestQueue` before the `SaveChanges` that saves the order, so the order and its requests commit together.
- **Cache**: `CatalogCacheOnEntityUpdates` (`Otlob.API/Services/InfrastructureServices.cs`) clears the catalog's output cache after a round that changed products, so new sold counts show up straight away.
- **Settings**: the `EntityUpdates` section in `appsettings.json` (`PollInterval`, `BatchSize`, `MaxRetries`, `Retention`).

## Admin endpoints

| Endpoint | What it does |
| --- | --- |
| `GET /api/admin/entity-updates` | Pending, failed and completed counts, and the oldest pending request. |
| `GET /api/admin/entity-updates/failed` | Requests that used up their retries, with the error in `notes`. |
| `POST /api/admin/entity-updates/retry-failed` | Puts them back in the queue. |
| `POST /api/admin/entity-updates/process` | Processes pending requests now. |

## Adding another cached column

1. Add the property to the entity and a migration. Backfill existing rows in the migration if needed.
2. Add the property to the right `AddTarget` call in `ServicesHandler`, or add a new `AddTarget` for a new entity. It must live in the same database.
3. Queue requests wherever the source data changes (and where it's undone), with `EntityUpdateRequest.For<TEntity>(id)`. Prefer `Increment`, `Decrement`, `Maximum` and `Minimum`, whose result doesn't depend on order.
4. Test it like `Otlob.Tests/Api/EntityUpdateRequestTests.cs`: the tests run the processor on demand with `Factory.ProcessEntityUpdatesAsync()`.

## Updating the library

Change the code in `D:\Projects\EntityUpdateRequests`, bump `<Version>` in its `Directory.Build.props`, and run its `scripts\pack.ps1`. That tests it, packs it and copies it to `D:\NuGet\local`. Then update the version of both package references in Otlob (`Otlob.Core.csproj` and `Otlob.Repository.csproj`).
