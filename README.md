# Otlob

An online store: an ASP.NET Core 8 REST API (EF Core 8, SQL Server, ASP.NET Core Identity with JWT) and an Angular 21 storefront.

Shoppers browse and search the catalog, keep a basket (signed in or not), save a wishlist, check out with cash on delivery or a card (Stripe), apply coupons, track and cancel orders, and review products they've bought. Admins manage products and their pictures, brands, categories, coupons and orders.

## Projects

| Folder | What it holds |
| --- | --- |
| `Otlob.Core` | Entities, repository and service interfaces, specifications, domain rules (order status changes, coupon validation), options. No dependencies on other projects. |
| `Otlob.Repository` | EF Core `AppDbContext` (catalog, baskets, orders, reviews, wishlist, coupons) and `IdentityContext` (users, addresses, refresh tokens), entity configurations, migrations, repositories and seed data. |
| `Otlob.Service` | Business logic: orders (stock, coupons, cancellation), payments (Stripe), reviews, coupons, email sending. |
| `Otlob.API` | Controllers, DTOs, mapping, JWT and refresh tokens, rate limiting, output caching, file uploads, health checks, logging, startup. |
| `Otlob.Tests` | xUnit integration tests that run the real API against a throwaway SQL Server database, plus unit tests for the domain rules. |
| `Otlob.Client` | The Angular storefront and admin screens. |

## Running it locally

You need the .NET 8 runtime (any SDK from 8 up), Node.js 22, and SQL Server. The default connection string in `Otlob.API/appsettings.json` uses the local default instance (`Server=.`) with Windows authentication.

Otlob also uses the `EntityUpdateRequests` and `EntityUpdateRequests.EntityFrameworkCore` packages, built from the separate `EntityUpdateRequests` repository into the local NuGet folder `D:\NuGet\local`. On a machine without that folder, pack them there first (`scripts\pack.ps1` in that repository) and register it once:

```powershell
dotnet nuget add source D:\NuGet\local --name LocalPackages
```

1. Set the secrets the API needs. They live in .NET user secrets, outside the repository:

   ```powershell
   dotnet user-secrets set "Jwt:Key" "<a random string of at least 32 characters>" --project Otlob.API
   ```

   ```powershell
   dotnet user-secrets set "SeedAdmin:Email" "admin@otlob.local" --project Otlob.API
   ```

   ```powershell
   dotnet user-secrets set "SeedAdmin:Password" "<a password with upper, lower, digit and symbol>" --project Otlob.API
   ```

   The API refuses to start without a valid `Jwt:Key`. The `SeedAdmin` values create an admin account on first start; `dotnet user-secrets list --project Otlob.API` shows what's set.

2. Start the API (it applies migrations and seeds demo data on startup):

   ```powershell
   dotnet run --project Otlob.API --launch-profile http
   ```

   Swagger UI: `http://localhost:5120/swagger`. Health check: `http://localhost:5120/health`.

3. Start the storefront in another terminal. Its dev server forwards `/api`, `/images` and `/uploads` to the API on port 5120:

   ```powershell
   cd Otlob.Client; npm install; npm start
   ```

   Open `http://localhost:4200`. Sign in with the `SeedAdmin` account and use the **Admin** menu item for the admin screens.

The demo data is 6 brands, 4 categories, 20 products (one sold out), 4 delivery methods and a `WELCOME10` coupon for 10% off.

### Emails

Without SMTP settings, emails (email confirmation, password reset) are saved as `.html` files in `Otlob.API/App_Data/emails` so you can open the links by hand. To send real email, set `Email:Host`, `Email:Port`, `Email:UserName` and `Email:Password` (user secrets or environment variables).

### Card payments (Stripe)

Card payments are off until a Stripe key is configured; cash on delivery always works. To turn them on with a Stripe test account:

```powershell
dotnet user-secrets set "Payments:Stripe:SecretKey" "sk_test_..." --project Otlob.API
```

```powershell
dotnet user-secrets set "Payments:Stripe:PublishableKey" "pk_test_..." --project Otlob.API
```

Orders are marked paid by Stripe's webhook. Locally, forward webhooks with the Stripe CLI and store the signing secret it prints:

```powershell
stripe listen --forward-to http://localhost:5120/api/payments/webhook
```

```powershell
dotnet user-secrets set "Payments:Stripe:WebhookSecret" "whsec_..." --project Otlob.API
```

Prices are in Egyptian pounds (`Payments:Currency`, default `egp`).

## Running with Docker

`docker-compose.yml` runs SQL Server, the API and the storefront (served by nginx, which also proxies the API so everything is on one origin).

```powershell
Copy-Item .env.example .env
```

Fill in `.env` (at least `SQL_SA_PASSWORD` and `JWT_KEY`), then:

```powershell
docker compose up --build
```

Storefront: `http://localhost:8080`. API directly: `http://localhost:5000` (Swagger at `/swagger`). Uploaded pictures and saved emails are kept in the `api-data` volume, the database in `sqlserver-data`.

## Tests

```powershell
dotnet test
```

The API tests start the real application in memory and create a uniquely named database on SQL Server LocalDB (`(localdb)\MSSQLLocalDB`), which is deleted afterwards. To use another server, set `OTLOB_TEST_SQL` to a connection string without a database name. Email sending and Stripe's API are replaced with fakes; webhook signatures are still verified with the real Stripe library.

```powershell
cd Otlob.Client; npx ng test --watch=false
```

GitHub Actions (`.github/workflows/ci.yml`) runs both test suites on every push to `master` and on pull requests, using a SQL Server service container.

## How things work

- **Stock** is taken when an order is placed, with a single conditional `UPDATE` per product inside a transaction, so two buyers can't both get the last unit and a failed order changes nothing. Cancelling an order puts the stock back. Baskets are checked against stock but don't reserve it.
- **Order status** moves Pending → Confirmed (cash on delivery, by an admin) or PaymentReceived (card, by the Stripe webhook) → Shipped → Delivered. Customers can cancel until the order is paid or confirmed; admins until it ships. Cancelling a paid order refunds it through Stripe. Card orders still unpaid after `Payments:UnpaidOrderTimeoutMinutes` (60) are cancelled automatically, and a payment that arrives afterwards is refunded.
- **Prices** always come from the catalog: the basket refreshes them, and the order copies them (with the product name, picture, delivery cost and discount) so later catalog changes don't alter past orders.
- **Baskets** are keyed by an id the client generates, so they work without signing in. Signing in merges the anonymous basket into the user's own; after that only that user can read or change it. Baskets untouched for 30 days are deleted.
- **Sign-in** returns a 30-minute access token and a 14-day refresh token. Refresh tokens rotate on every use; reusing an old one signs the user out everywhere. Changing or resetting the password also signs out every device. Five wrong passwords lock the account for five minutes. Login, register, refresh and the password endpoints are rate-limited per IP (`RateLimiting:AuthPermitLimit` per `AuthWindowSeconds`). Set `Auth:RequireConfirmedEmail` to `true` to block sign-in until the email is confirmed.
- **Reviews** are limited to one per user per product, and only for products in a paid, confirmed, shipped or delivered order. The product keeps its average rating and review count, so the catalog can sort by rating.
- **Catalog responses** (products, brands, categories, delivery methods) are output-cached for five minutes and cleared whenever an admin changes the catalog, an order changes stock, or a review changes a rating.
- **Product pictures** are uploaded by admins (JPEG, PNG, GIF or WebP up to 5 MB, checked by content, not file name), stored under `App_Data/uploads` and served at `/uploads`. The first upload replaces the placeholder picture.
- **Errors** are returned as [problem details](https://www.rfc-editor.org/rfc/rfc7807) (`application/problem+json`); validation errors list each failing field under `errors`.
- **Logs** go to the console and to daily files in `logs/` (Serilog, configured in the `Serilog` section).
- **Cached statistics** (a product's sold quantity, a customer's order count and total spent) are updated in the background by *entity update requests* (the `EntityUpdateRequests` packages), queued in the same transaction as the order that causes them. They lag a few seconds behind new orders. See [docs/entity-update-requests.md](docs/entity-update-requests.md).

## API overview

Full request and response shapes are in Swagger. "User" needs a bearer token; "Admin" needs the Admin role.

| Area | Endpoints |
| --- | --- |
| Account | `POST /api/account/register`, `login`, `refresh`, `logout`, `forgot-password`, `reset-password`, `confirm-email`; User: `GET /api/account`, `GET`/`PUT /api/account/address`, `POST /api/account/change-password`, `resend-confirmation`; `GET /api/account/emailexists?email=` |
| Catalog | `GET /api/products` (`pageIndex`, `pageSize` ≤ 50, `sort` = `name`/`priceAsc`/`priceDesc`/`rating`/`newest`, `brandId`, `categoryId`, `minPrice`, `maxPrice`, `inStock`, `search`), `GET /api/products/{id}`, `GET /api/brands`, `GET /api/categories`; Admin: create/update/delete products, brands and categories; `POST /api/products/{id}/images` (multipart `file`, `?setAsMain=true`), `PUT /api/products/{id}/images/{imageId}/main`, `DELETE /api/products/{id}/images/{imageId}` |
| Reviews | `GET /api/products/{id}/reviews`; User: `POST /api/products/{id}/reviews` (create or update), `DELETE /api/products/{id}/reviews/mine`; Admin: `DELETE /api/products/{id}/reviews/{reviewId}` |
| Wishlist | User: `GET /api/wishlist`, `PUT`/`DELETE /api/wishlist/{productId}` |
| Basket | `GET /api/basket/{id}`, `POST /api/basket` (`{ id, items: [{ productId, quantity }] }`), `DELETE /api/basket/{id}`; User: `POST /api/basket/merge` (`{ basketId }`) |
| Orders | `GET /api/orders/delivery-methods`; User: `POST /api/orders` (`basketId`, `deliveryMethodId`, `shipToAddress`, `paymentMethod` = `CashOnDelivery`/`Card`, `couponCode`), `GET /api/orders`, `GET /api/orders/{id}`, `POST /api/orders/{id}/cancel`; Admin: `GET /api/admin/orders` (`status`, `search`, paging), `GET /api/admin/orders/{id}`, `PUT /api/admin/orders/{id}/status` |
| Payments | `GET /api/payments/config`; User: `POST /api/payments/{orderId}` (returns the Stripe client secret); `POST /api/payments/webhook` (Stripe) |
| Coupons | `POST /api/coupons/quote` (`code`, `basketId`); Admin: `GET`/`POST /api/admin/coupons`, `GET`/`PUT`/`DELETE /api/admin/coupons/{id}` |
| Entity updates | Admin: `GET /api/admin/entity-updates`, `GET /api/admin/entity-updates/failed`, `POST /api/admin/entity-updates/retry-failed`, `POST /api/admin/entity-updates/process` |
| Health | `GET /health` |

## Configuration

| Key | Purpose |
| --- | --- |
| `ConnectionStrings:DefaultConnection` | SQL Server database used by both contexts. |
| `Jwt:Key` (secret), `Jwt:Issuer`, `Jwt:Audience`, `Jwt:ExpiryInMinutes`, `Jwt:RefreshTokenExpiryInDays` | Token settings. The key must be at least 32 bytes. |
| `SeedAdmin:Email`, `SeedAdmin:Password` (secret) | Optional admin account created at startup. |
| `Auth:RequireConfirmedEmail` | Block sign-in until the email is confirmed (default `false`). |
| `RateLimiting:AuthPermitLimit`, `RateLimiting:AuthWindowSeconds` | Limit for the sign-in and password endpoints, per IP. |
| `Cors:AllowedOrigins` | Front-end origins allowed to call the API directly. |
| `ClientApp:BaseUrl` | Storefront address used in email links. |
| `Payments:Currency`, `Payments:UnpaidOrderTimeoutMinutes`, `Payments:Stripe:*` (secrets) | Card payments. |
| `Email:*` | SMTP settings, or `Email:PickupDirectory` for saved emails. |
| `Storage:UploadsPath` | Where uploaded pictures are stored. |
| `EntityUpdates:PollInterval`, `BatchSize`, `MaxRetries`, `Retention` | Background processing of entity update requests. |
| `ForwardedHeaders:Enabled`, `Swagger:Enabled` | Behind a reverse proxy; Swagger outside Development. |

## Migrations

The EF Core CLI is pinned as a local tool. Restore it once with `dotnet tool restore`, then:

```powershell
dotnet ef migrations add <Name> -p Otlob.Repository -s Otlob.API -c AppDbContext -o Context/Migrations/AppDb
```

```powershell
dotnet ef migrations add <Name> -p Otlob.Repository -s Otlob.API -c IdentityContext -o Context/Migrations
```

Migrations are applied automatically when the API starts.
