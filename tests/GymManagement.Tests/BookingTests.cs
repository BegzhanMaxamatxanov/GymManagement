using GymManagementApi.Models;
using Microsoft.EntityFrameworkCore;

namespace GymManagement.Tests;

[Collection(ClubCollection.Name)]
public sealed class BookingTests(ClubApp app)
{
    [Theory]
    [InlineData(2, "03:00")]
    [InlineData(2, "10:17")]
    [InlineData(-1, "10:00")]
    [InlineData(400, "10:00")]
    public async Task ImpossibleTimesAreRejected(int dayOffset, string slot)
    {
        var (client, _, _) = await app.ClientWithPass("Yearly");
        var trainer = (await app.TrainerIds())[0];

        var (status, _) = await client.Post("/api/bookings",
            new { trainerId = trainer, sessionDate = await app.Day(dayOffset), timeSlot = slot });

        Assert.Equal(400, status);
    }

    [Fact]
    public async Task BookingNeedsAPassOnTheSessionDate()
    {
        var client = await app.Register();
        var trainer = (await app.TrainerIds())[0];

        var (status, _) = await client.Post("/api/bookings",
            new { trainerId = trainer, sessionDate = await app.Day(3), timeSlot = "07:00" });

        Assert.Equal(400, status);
    }

    [Fact]
    public async Task AClientCannotBeInTwoPlacesEvenWithParallelRequests()
    {
        var (client, _, _) = await app.ClientWithPass("Yearly");
        var trainers = await app.TrainerIds();
        for (var offset = 5; offset < 10; offset++)
        {
            var date = await app.Day(offset);
            var results = await Task.WhenAll(trainers.Take(2).Select(trainer =>
                client.Post("/api/bookings", new { trainerId = trainer, sessionDate = date, timeSlot = "08:00" })));

            Assert.Equal(new[] { 201, 409 }, results.Select(r => r.Status).Order().ToArray());
        }
    }

    [Fact]
    public async Task ASessionCanBeCompletedOnlyAfterItStarts()
    {
        var (client, _, _) = await app.ClientWithPass("Yearly");
        var coach = await app.Login("trainer@gym.com", "Trainer123!");
        var (_, profile) = await coach.Get("/api/trainers");
        var card = profile.EnumerateArray().Single(t => t.GetProperty("userId").ValueKind == System.Text.Json.JsonValueKind.Number);
        var (_, booking) = await client.Post("/api/bookings",
            new { trainerId = card.GetProperty("id").GetInt32(), sessionDate = await app.Day(12), timeSlot = "09:00" });
        var id = booking.GetProperty("id").GetInt32();
        Assert.Equal(200, (await coach.Patch($"/api/bookings/{id}/status", new { status = "Confirmed" })).Status);
        Assert.Equal(400, (await coach.Patch($"/api/bookings/{id}/status", new { status = "Completed" })).Status);

        var yesterday = DateOnly.Parse(await app.Day(-1));
        await app.WithDb(db => db.SessionBookings.Where(b => b.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.SessionDate, yesterday)));

        Assert.Equal(200, (await coach.Patch($"/api/bookings/{id}/status", new { status = "NoShow" })).Status);
    }

    [Fact]
    public async Task UnconfirmedRequestsExpire()
    {
        var (client, _, _) = await app.ClientWithPass("Yearly");
        var trainer = (await app.TrainerIds())[1];
        var (_, booking) = await client.Post("/api/bookings",
            new { trainerId = trainer, sessionDate = await app.Day(13), timeSlot = "09:00" });
        var id = booking.GetProperty("id").GetInt32();
        var yesterday = DateOnly.Parse(await app.Day(-1));
        await app.WithDb(db => db.SessionBookings.Where(b => b.Id == id)
            .ExecuteUpdateAsync(s => s.SetProperty(b => b.SessionDate, yesterday)));

        await client.Get("/api/bookings");

        await app.WithDb(async db => Assert.Equal(BookingStatus.Cancelled, (await db.SessionBookings.FindAsync(id))!.Status));
    }

    [Fact]
    public async Task ArchivingACoachKeepsHistoryAndHidesTheCard()
    {
        var admin = await app.Admin();
        var (created, coach) = await admin.Post("/api/trainers", new { name = "Short Stay", specialization = "Йога и растяжка", experienceYears = 2 });
        Assert.Equal(201, created);
        var id = coach.GetProperty("id").GetInt32();
        var (client, _, _) = await app.ClientWithPass("Yearly");
        var (_, booking) = await client.Post("/api/bookings", new { trainerId = id, sessionDate = await app.Day(14), timeSlot = "10:00" });
        Assert.Equal(409, (await admin.Delete($"/api/trainers/{id}")).Status);
        await admin.Patch($"/api/bookings/{booking.GetProperty("id").GetInt32()}/status", new { status = "Cancelled" });

        Assert.Equal(200, (await admin.Delete($"/api/trainers/{id}")).Status);

        Assert.Equal(404, (await app.Anonymous().Get($"/api/trainers/{id}")).Status);
        await app.WithDb(async db => Assert.True(await db.SessionBookings.AnyAsync(b => b.TrainerId == id)));
    }

    [Fact]
    public async Task PublicCoachListHidesAccountsAndInventedRatings()
    {
        var (_, trainers) = await app.Anonymous().Get("/api/trainers");

        foreach (var trainer in trainers.EnumerateArray())
        {
            Assert.False(trainer.TryGetProperty("rating", out _));
            Assert.Equal(System.Text.Json.JsonValueKind.Null, trainer.GetProperty("userId").ValueKind);
        }
    }

    [Fact]
    public async Task ClientsSeeOnlyPlansAssignedToThem()
    {
        var client = await app.Register();
        var admin = await app.Admin();
        Assert.Equal(0, (await client.Get("/api/workout-plans")).Body.GetArrayLength());
        var plan = (await admin.Get("/api/workout-plans")).Body[0].GetProperty("id").GetInt32();
        var coach = await app.Login("trainer@gym.com", "Trainer123!");
        Assert.Equal(403, (await coach.Post($"/api/workout-plans/{plan}/assignments", new { userId = client.UserId })).Status);

        Assert.Equal(200, (await admin.Post($"/api/workout-plans/{plan}/assignments", new { userId = client.UserId })).Status);

        Assert.Equal(1, (await client.Get("/api/workout-plans")).Body.GetArrayLength());
        var (_, feed) = await client.Get("/api/notifications");
        Assert.True(feed.GetProperty("unread").GetInt32() > 0);
    }

    [Fact]
    public async Task ProgressIsStoredOnTheServer()
    {
        var client = await app.Register();
        await client.Post("/api/progress/workouts/today");
        await client.Post("/api/progress/workouts/today");
        await client.Put("/api/progress/records/bench", new { weightKg = 82.5 });

        var (_, progress) = await client.Get("/api/progress");

        Assert.Equal(1, progress.GetProperty("workoutDates").GetArrayLength());
        Assert.Equal(82.5m, progress.GetProperty("records").GetProperty("bench").GetDecimal());
    }

    [Fact]
    public async Task InlineImagesAreRejectedAndReportsExport()
    {
        var admin = await app.Admin();
        var (status, _) = await admin.Post("/api/exercises",
            new { name = "Inline", description = "d", muscleGroup = "Core", imageUrl = "data:image/png;base64,AAAA" });
        Assert.Equal(400, status);

        var csv = await admin.Http.GetAsync("/api/analytics/revenue.csv");
        Assert.True(csv.IsSuccessStatusCode);
        Assert.Equal("text/csv", csv.Content.Headers.ContentType!.MediaType);
        Assert.Equal(200, (await admin.Get("/api/analytics/revenue")).Status);
        Assert.Equal(200, (await admin.Get("/api/audit")).Status);
    }
}
