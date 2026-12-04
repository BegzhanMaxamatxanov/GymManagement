namespace GymManagement.Tests;

[Collection(ClubCollection.Name)]
public sealed class MembershipTests(ClubApp app)
{
    [Fact]
    public async Task ADifferentTariffIsQueuedInsteadOfBurningPaidTime()
    {
        var (client, admin, yearly) = await app.ClientWithPass("Yearly");

        var (status, queued) = await admin.Post("/api/memberships",
            new { userId = client.UserId, type = "Monthly", payAtReception = true });

        Assert.Equal(201, status);
        Assert.True(queued.GetProperty("isUpcoming").GetBoolean());
        var (_, current) = await client.Get($"/api/memberships/{yearly}");
        Assert.Equal("Active", current.GetProperty("status").GetString());
        Assert.Equal(current.GetProperty("endDate").GetDateTime(), queued.GetProperty("startDate").GetDateTime());
    }

    [Fact]
    public async Task ReceptionSalesCountAsRevenueAndCancellationRefunds()
    {
        var client = await app.Register();
        var admin = await app.Admin();
        var before = (await admin.Get("/api/analytics/summary")).Body.GetProperty("totalRevenue").GetDecimal();

        var (_, sold) = await admin.Post("/api/memberships", new { userId = client.UserId, type = "Yearly", payAtReception = true });
        var afterSale = (await admin.Get("/api/analytics/summary")).Body.GetProperty("totalRevenue").GetDecimal();
        Assert.Equal(sold.GetProperty("pricePaid").GetDecimal(), afterSale - before);

        var (cancelled, _) = await admin.Delete($"/api/memberships/{sold.GetProperty("id").GetInt32()}");

        Assert.Equal(200, cancelled);
        var refund = (await client.Get("/api/wallet")).Body.GetProperty("balance").GetDecimal();
        Assert.InRange(refund, 148m, 149m);
        var afterRefund = (await admin.Get("/api/analytics/summary")).Body.GetProperty("totalRevenue").GetDecimal();
        Assert.Equal(afterSale - refund, afterRefund);
    }

    [Fact]
    public async Task AdministrativeFreezeRecordsWhenItStarted()
    {
        var (_, admin, id) = await app.ClientWithPass();
        var (_, pass) = await admin.Get($"/api/memberships/{id}");

        var (status, frozen) = await admin.Put($"/api/memberships/{id}", new
        {
            startDate = pass.GetProperty("startDate").GetDateTime(),
            endDate = pass.GetProperty("endDate").GetDateTime(),
            type = "Monthly",
            status = "Frozen"
        });

        Assert.Equal(200, status);
        Assert.NotNull(frozen.GetProperty("frozenAt").GetString());
        Assert.Equal(1, frozen.GetProperty("freezeCount").GetInt32());
    }

    [Fact]
    public async Task ARenewalRestoresTheRightToFreeze()
    {
        var (client, admin, id) = await app.ClientWithPass();
        Assert.Equal(200, (await client.Post($"/api/memberships/{id}/freeze")).Status);
        Assert.Equal(200, (await client.Post($"/api/memberships/{id}/unfreeze")).Status);
        Assert.Equal(400, (await client.Post($"/api/memberships/{id}/freeze")).Status);

        await admin.Post("/api/memberships", new { userId = client.UserId, type = "Monthly", payAtReception = true });

        Assert.Equal(200, (await client.Post($"/api/memberships/{id}/freeze")).Status);
    }

    [Fact]
    public async Task AdministratorChangesTariffPrices()
    {
        var admin = await app.Admin();
        var (status, _) = await admin.Put("/api/tariffs/Quarterly", new { name = "APEX PRO", price = 95, isActive = true });
        Assert.Equal(200, status);

        var (_, tariffs) = await app.Anonymous().Get("/api/tariffs");

        Assert.Contains(tariffs.EnumerateArray(), t => t.GetProperty("price").GetDecimal() == 95);
    }

    [Fact]
    public async Task OnlyReceptionLetsClientsInAndOnlyOncePerVisit()
    {
        var (client, admin, _) = await app.ClientWithPass();
        Assert.Equal(403, (await client.Post("/api/check-ins", new { userId = client.UserId })).Status);
        var (_, pass) = await client.Post("/api/check-ins/pass");

        var (first, _) = await admin.Post("/api/check-ins", new { passCode = pass.GetProperty("code").GetString() });
        var (second, _) = await admin.Post("/api/check-ins", new { userId = client.UserId });

        Assert.Equal(200, first);
        Assert.Equal(400, second);
    }

    [Fact]
    public async Task APassThatHasNotStartedDoesNotOpenTheGate()
    {
        var client = await app.Register();
        var admin = await app.Admin();
        await admin.Post("/api/memberships",
            new { userId = client.UserId, type = "Monthly", payAtReception = true, startDate = DateTime.UtcNow.AddDays(10) });

        Assert.Equal(400, (await client.Post("/api/check-ins/pass")).Status);
        Assert.Equal(400, (await admin.Post("/api/check-ins", new { userId = client.UserId })).Status);
    }

    [Fact]
    public async Task MovingAClientToStaffRefundsThePass()
    {
        var (client, admin, id) = await app.ClientWithPass();

        var (status, summary) = await admin.Put($"/api/users/{client.UserId}/role", new { role = "Trainer" });

        Assert.Equal(200, status);
        Assert.True(summary.GetProperty("balance").GetDecimal() > 0);
        Assert.Equal("Cancelled", (await admin.Get($"/api/memberships/{id}")).Body.GetProperty("status").GetString());
    }
}
