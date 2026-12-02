using System.Net;
using System.Net.Http.Json;
using Otlob.Tests.Infrastructure;

namespace Otlob.Tests.Api
{
    public class AccountTests(OtlobApiFactory factory) : ApiTestBase(factory)
    {
        [Fact]
        public async Task Register_returns_tokens_and_sends_a_confirmation_email()
        {
            var email = $"{Unique("new")}@example.test";
            var response = await Anonymous().PostAsJsonAsync("/api/account/register", new { displayName = "New Shopper", email, password = "Strong-Pass-1!" });

            await ExpectAsync(response, HttpStatusCode.OK);
            var user = await ReadAsync(response);
            Assert.Equal("New Shopper", user["displayName"]!.GetValue<string>());
            Assert.False(user["emailConfirmed"]!.GetValue<bool>());
            Assert.False(string.IsNullOrEmpty(user["token"]!.GetValue<string>()));
            Assert.False(string.IsNullOrEmpty(user["refreshToken"]!.GetValue<string>()));
            Assert.Empty(user["roles"]!.AsArray());
            Assert.NotNull(Factory.Emails.LastTo(email, "Confirm"));
        }

        [Fact]
        public async Task Register_rejects_duplicates_weak_passwords_and_bad_input()
        {
            var existing = await RegisterAsync();

            var duplicate = await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/register", new { displayName = "Again", email = existing.Email, password = "Strong-Pass-1!" }), HttpStatusCode.BadRequest);
            Assert.NotNull(duplicate["errors"]!["Email"]);

            var weak = await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/register", new { displayName = "Weak", email = $"{Unique("weak")}@example.test", password = "abc" }), HttpStatusCode.BadRequest);
            Assert.Contains(weak["errors"]!.AsObject(), e => e.Key.StartsWith("Password"));

            var invalid = await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/register", new { displayName = "X", email = "not-an-email", password = "Strong-Pass-1!" }), HttpStatusCode.BadRequest);
            Assert.NotNull(invalid["errors"]!["Email"]);
            Assert.NotNull(invalid["errors"]!["DisplayName"]);
        }

        [Fact]
        public async Task Login_and_current_user()
        {
            var user = await RegisterAsync();

            var wrong = await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/login", new { email = user.Email, password = "wrong" }), HttpStatusCode.Unauthorized);
            Assert.Equal("Invalid email or password", wrong["detail"]!.GetValue<string>());

            await ExpectAsync(await Anonymous().PostAsJsonAsync("/api/account/login", new { email = user.Email, password = user.Password }), HttpStatusCode.OK);

            await ExpectProblemAsync(await Anonymous().GetAsync("/api/account"), HttpStatusCode.Unauthorized);
            var me = await GetJsonAsync(user.Client, "/api/account");
            Assert.Equal(user.Email, me["email"]!.GetValue<string>());

            Assert.True((await GetJsonAsync(Anonymous(), $"/api/account/emailexists?email={Uri.EscapeDataString(user.Email)}")).GetValue<bool>());
            Assert.False((await GetJsonAsync(Anonymous(), "/api/account/emailexists?email=nobody%40example.test")).GetValue<bool>());
        }

        [Fact]
        public async Task Account_locks_after_five_failed_logins()
        {
            var user = await RegisterAsync();
            for (var i = 0; i < 5; i++)
                await Anonymous().PostAsJsonAsync("/api/account/login", new { email = user.Email, password = "wrong" });

            // Even the right password is refused while locked out.
            var locked = await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/login", new { email = user.Email, password = user.Password }), HttpStatusCode.Unauthorized);
            Assert.Contains("Too many failed attempts", locked["detail"]!.GetValue<string>());
        }

        [Fact]
        public async Task Address_can_be_saved_and_updated()
        {
            var user = await RegisterAsync();
            await ExpectProblemAsync(await user.Client.GetAsync("/api/account/address"), HttpStatusCode.NotFound);

            await ExpectAsync(await user.Client.PutAsJsonAsync("/api/account/address", Address), HttpStatusCode.OK);
            await ExpectAsync(await user.Client.PutAsJsonAsync("/api/account/address", new { firstName = "Mona", lastName = "Ali", street = "2 Nile St", city = "Giza", country = "Egypt" }), HttpStatusCode.OK);

            Assert.Equal("Giza", (await GetJsonAsync(user.Client, "/api/account/address"))["city"]!.GetValue<string>());
            await ExpectProblemAsync(await user.Client.PutAsJsonAsync("/api/account/address", new { firstName = "A" }), HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Refresh_rotates_tokens_and_reuse_signs_out_everywhere()
        {
            var user = await RegisterAsync();

            var first = await Anonymous().PostAsJsonAsync("/api/account/refresh", new { refreshToken = user.RefreshToken });
            await ExpectAsync(first, HttpStatusCode.OK);
            var rotated = (await ReadAsync(first))["refreshToken"]!.GetValue<string>();
            Assert.NotEqual(user.RefreshToken, rotated);

            // The old token is now spent. Using it again looks like theft, so the new one is revoked too.
            await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/refresh", new { refreshToken = user.RefreshToken }), HttpStatusCode.Unauthorized);
            await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/refresh", new { refreshToken = rotated }), HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Logout_revokes_the_refresh_token()
        {
            var user = await RegisterAsync();
            await ExpectAsync(await Anonymous().PostAsJsonAsync("/api/account/logout", new { refreshToken = user.RefreshToken }), HttpStatusCode.NoContent);
            await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/refresh", new { refreshToken = user.RefreshToken }), HttpStatusCode.Unauthorized);
        }

        [Fact]
        public async Task Change_password_signs_out_other_sessions()
        {
            var user = await RegisterAsync();

            var badCurrent = await user.Client.PostAsJsonAsync("/api/account/change-password", new { currentPassword = "wrong", newPassword = "Another-Pass-2!" });
            await ExpectProblemAsync(badCurrent, HttpStatusCode.BadRequest);

            var changed = await user.Client.PostAsJsonAsync("/api/account/change-password", new { currentPassword = user.Password, newPassword = "Another-Pass-2!" });
            await ExpectAsync(changed, HttpStatusCode.OK);

            await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/refresh", new { refreshToken = user.RefreshToken }), HttpStatusCode.Unauthorized);
            await ExpectAsync(await Anonymous().PostAsJsonAsync("/api/account/login", new { email = user.Email, password = "Another-Pass-2!" }), HttpStatusCode.OK);
        }

        [Fact]
        public async Task Password_can_be_reset_with_the_emailed_link()
        {
            var user = await RegisterAsync();

            // Same answer whether or not the email is registered.
            await ExpectAsync(await Anonymous().PostAsJsonAsync("/api/account/forgot-password", new { email = "nobody@example.test" }), HttpStatusCode.NoContent);
            await ExpectAsync(await Anonymous().PostAsJsonAsync("/api/account/forgot-password", new { email = user.Email }), HttpStatusCode.NoContent);

            var email = Factory.Emails.LastTo(user.Email, "Reset");
            Assert.NotNull(email);
            var token = FakeEmailService.QueryValue(email, "token");

            var bad = await Anonymous().PostAsJsonAsync("/api/account/reset-password", new { email = user.Email, token = "bogus", newPassword = "Reset-Pass-3!" });
            await ExpectProblemAsync(bad, HttpStatusCode.BadRequest);

            var reset = await Anonymous().PostAsJsonAsync("/api/account/reset-password", new { email = user.Email, token, newPassword = "Reset-Pass-3!" });
            await ExpectAsync(reset, HttpStatusCode.NoContent);

            await ExpectAsync(await Anonymous().PostAsJsonAsync("/api/account/login", new { email = user.Email, password = "Reset-Pass-3!" }), HttpStatusCode.OK);
            await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/refresh", new { refreshToken = user.RefreshToken }), HttpStatusCode.Unauthorized);

            // A reset link only works once.
            await ExpectProblemAsync(await Anonymous().PostAsJsonAsync("/api/account/reset-password", new { email = user.Email, token, newPassword = "Reset-Pass-4!" }), HttpStatusCode.BadRequest);
        }

        [Fact]
        public async Task Email_can_be_confirmed_with_the_emailed_link()
        {
            var user = await RegisterAsync();
            var email = Factory.Emails.LastTo(user.Email, "Confirm")!;

            var confirm = await Anonymous().PostAsJsonAsync("/api/account/confirm-email", new
            {
                userId = FakeEmailService.QueryValue(email, "userId"),
                token = FakeEmailService.QueryValue(email, "token"),
            });
            await ExpectAsync(confirm, HttpStatusCode.NoContent);

            Assert.True((await GetJsonAsync(user.Client, "/api/account"))["emailConfirmed"]!.GetValue<bool>());
            await ExpectProblemAsync(await user.Client.PostAsync("/api/account/resend-confirmation", null), HttpStatusCode.BadRequest);
        }
    }
}
