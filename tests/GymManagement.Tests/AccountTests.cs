namespace GymManagement.Tests;

[Collection(ClubCollection.Name)]
public sealed class AccountTests(ClubApp app)
{
    [Fact]
    public async Task NewClientStartsWithEmptyWalletAndCannotTopItUp()
    {
        var client = await app.Register();

        var (_, wallet) = await client.Get("/api/wallet");
        Assert.Equal(0, wallet.GetProperty("balance").GetDecimal());

        var (selfTopUp, _) = await client.Post("/api/wallet/topup", new { amount = 100 });
        Assert.Contains(selfTopUp, new[] { 404, 405 });
        var (adminRoute, _) = await client.Post($"/api/wallet/admin-topup/{client.UserId}", new { amount = 100 });
        Assert.Equal(403, adminRoute);
        var (purchase, _) = await client.Post("/api/memberships", new { type = "Monthly" });
        Assert.Equal(400, purchase);
    }

    [Fact]
    public async Task RegistrationRequiresAcceptedTerms()
    {
        var email = $"terms-{Guid.NewGuid():N}@club.dev";
        var anonymous = app.Anonymous();
        var (_, started) = await anonymous.Post("/api/auth/start-register", new { name = "No Terms", email });
        var (_, verified) = await anonymous.Post("/api/auth/verify-register-email",
            new { challengeToken = started.GetProperty("challengeToken").GetString(), code = app.Mail.LastCode(email) });

        var (status, _) = await anonymous.Post("/api/auth/complete-register",
            new { registrationToken = verified.GetProperty("registrationToken").GetString(), role = "User", password = "Passw0rd-1" });

        Assert.Equal(400, status);
    }

    [Fact]
    public async Task RegisteringAnExistingEmailLooksLikeANewOne()
    {
        var (status, body) = await app.Anonymous().Post("/api/auth/start-register", new { name = "Someone", email = "user@gym.com" });

        Assert.Equal(200, status);
        Assert.False(string.IsNullOrEmpty(body.GetProperty("challengeToken").GetString()));
    }

    [Fact]
    public async Task FiveWrongPasswordsLockTheAccount()
    {
        var client = await app.Register();
        for (var attempt = 0; attempt < 5; attempt++)
        {
            var (wrong, _) = await app.Anonymous().Post("/api/auth/login", new { email = client.Email, password = "nope-nope" });
            Assert.Equal(401, wrong);
        }

        var (locked, _) = await app.Anonymous().Post("/api/auth/login", new { email = client.Email, password = client.Password });

        Assert.Equal(429, locked);
    }

    [Fact]
    public async Task PasswordResetReplacesThePasswordAndRevokesSessions()
    {
        var client = await app.Register();
        var anonymous = app.Anonymous();
        var (_, challenge) = await anonymous.Post("/api/auth/forgot-password", new { email = client.Email });

        var (reset, _) = await anonymous.Post("/api/auth/reset-password", new
        {
            challengeToken = challenge.GetProperty("challengeToken").GetString(),
            code = app.Mail.LastCode(client.Email),
            newPassword = "Brand-New-Pass-2"
        });

        Assert.Equal(200, reset);
        Assert.Equal(401, (await client.Get("/api/auth/me")).Status);
        await app.Login(client.Email, "Brand-New-Pass-2");
    }

    [Fact]
    public async Task ChangingThePasswordRevokesOlderTokens()
    {
        var client = await app.Register();

        var (status, body) = await client.Put("/api/auth/me",
            new { name = "Renamed", currentPassword = client.Password, newPassword = "Another-Pass-3" });

        Assert.Equal(200, status);
        Assert.Equal(401, (await client.Get("/api/auth/me")).Status);
        var renewed = app.WithToken(body.GetProperty("token").GetString()!, client.UserId, client.Email, "Another-Pass-3");
        Assert.Equal(200, (await renewed.Get("/api/auth/me")).Status);
    }

    [Fact]
    public async Task DemotedAdministratorLosesAccessImmediately()
    {
        var admin = await app.Admin();
        var email = $"boss-{Guid.NewGuid():N}@club.dev";
        var (created, staff) = await admin.Post("/api/users/staff",
            new { name = "Temp Boss", email, password = "Boss-Pass-123", role = "Admin" });
        Assert.Equal(201, created);
        var boss = await app.Login(email, "Boss-Pass-123");

        await admin.Put($"/api/users/{staff.GetProperty("id").GetInt32()}/role", new { role = "User" });

        Assert.Equal(401, (await boss.Get("/api/users")).Status);
    }

    [Fact]
    public async Task BlockedAccountCannotSignIn()
    {
        var client = await app.Register();
        var admin = await app.Admin();

        await admin.Put($"/api/users/{client.UserId}/blocked", new { blocked = true });

        Assert.Equal(401, (await client.Get("/api/auth/me")).Status);
        var (login, _) = await app.Anonymous().Post("/api/auth/login", new { email = client.Email, password = client.Password });
        Assert.Equal(403, login);
    }

    [Fact]
    public async Task BrowserSessionUsesAnHttpOnlyCookieAndLogsOut()
    {
        var browser = new Session(app.CreateClient(), 0, string.Empty, string.Empty);
        var response = await browser.Http.PostAsync("/api/auth/login",
            System.Net.Http.Json.JsonContent.Create(new { email = "user@gym.com", password = "User123!" }));
        var cookie = Assert.Single(response.Headers.GetValues("Set-Cookie"));
        Assert.Contains("httponly", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("samesite=strict", cookie, StringComparison.OrdinalIgnoreCase);
        Assert.Equal(200, (await browser.Get("/api/auth/me")).Status);

        await browser.Post("/api/auth/logout");

        Assert.Equal(401, (await browser.Get("/api/auth/me")).Status);
    }

    [Fact]
    public async Task DeletedAccountIsAnonymizedAndRefunded()
    {
        var (client, admin, _) = await app.ClientWithPass();

        var (status, _) = await admin.Delete($"/api/users/{client.UserId}");

        Assert.Equal(200, status);
        Assert.Equal(401, (await client.Get("/api/auth/me")).Status);
        await app.WithDb(async db =>
        {
            var user = await db.Users.FindAsync(client.UserId);
            Assert.NotNull(user!.DeletedAt);
            Assert.DoesNotContain("@club.dev", user.Email);
            Assert.True(user.Balance > 0);
        });
    }

    [Fact]
    public async Task OperationalEndpointsBehaveOutsideDevelopment()
    {
        var anonymous = app.Anonymous();
        Assert.Equal(404, (await anonymous.Get("/swagger/v1/swagger.json")).Status);
        Assert.Equal(200, (await anonymous.Get("/health")).Status);
        Assert.Equal(200, (await anonymous.Get("/api/club/load")).Status);
        var response = await anonymous.Http.GetAsync("/");
        Assert.Equal("nosniff", Assert.Single(response.Headers.GetValues("X-Content-Type-Options")));
    }
}
