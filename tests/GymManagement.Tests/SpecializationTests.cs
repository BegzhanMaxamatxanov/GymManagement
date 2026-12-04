using System.Text.Json;

namespace GymManagement.Tests;

[Collection(ClubCollection.Name)]
public sealed class SpecializationTests(ClubApp app)
{
    [Fact]
    public async Task OnlyAdministratorsExtendTheList()
    {
        var client = await app.Register();
        var admin = await app.Admin();
        var name = $"Плавание {Guid.NewGuid():N}";

        Assert.Equal(403, (await client.Post("/api/specializations", new { name })).Status);
        var (created, entry) = await admin.Post("/api/specializations", new { name });
        Assert.Equal(201, created);
        Assert.Equal(409, (await admin.Post("/api/specializations", new { name = name.ToUpperInvariant() })).Status);

        Assert.Equal(200, (await admin.Delete($"/api/specializations/{entry.GetProperty("id").GetInt32()}")).Status);
    }

    [Fact]
    public async Task ACoachApplicantPicksFromTheList()
    {
        var (anonymous, token) = await VerifiedApplicant();

        var (unknown, _) = await anonymous.Post("/api/auth/complete-register", Application(token, "Что-то своё"));
        var (listed, _) = await anonymous.Post("/api/auth/complete-register", Application(token, "кроссфит"));

        Assert.Equal(400, unknown);
        Assert.Equal(200, listed);
    }

    [Fact]
    public async Task ACoachApplicantMustStateExperience()
    {
        var (anonymous, token) = await VerifiedApplicant();

        var (status, _) = await anonymous.Post("/api/auth/complete-register", new
        {
            registrationToken = token, role = "Trainer", password = "Passw0rd-1", acceptTerms = true, specialization = "Кроссфит"
        });

        Assert.Equal(400, status);
    }

    [Fact]
    public async Task ACardKeepsASpecializationRemovedFromTheList()
    {
        var admin = await app.Admin();
        var name = $"Гребля {Guid.NewGuid():N}";
        var (_, entry) = await admin.Post("/api/specializations", new { name });
        var (_, coach) = await admin.Post("/api/trainers", new { name = "Rowing Coach", specialization = name, experienceYears = 1 });
        var id = coach.GetProperty("id").GetInt32();
        await admin.Delete($"/api/specializations/{entry.GetProperty("id").GetInt32()}");

        var (kept, updated) = await admin.Put($"/api/trainers/{id}", new { name = "Rowing Coach", specialization = name, experienceYears = 2 });

        Assert.Equal(200, kept);
        Assert.Equal(name, updated.GetProperty("specialization").GetString());
        await admin.Delete($"/api/trainers/{id}");
    }

    private async Task<(Session Anonymous, string RegistrationToken)> VerifiedApplicant()
    {
        var email = $"coach-{Guid.NewGuid():N}@club.dev";
        var anonymous = app.Anonymous();
        var (_, started) = await anonymous.Post("/api/auth/start-register", new { name = "New Coach", email });
        var (_, verified) = await anonymous.Post("/api/auth/verify-register-email",
            new { challengeToken = started.GetProperty("challengeToken").GetString(), code = app.Mail.LastCode(email) });
        return (anonymous, verified.GetProperty("registrationToken").GetString()!);
    }

    private static object Application(string token, string specialization) => new
    {
        registrationToken = token, role = "Trainer", password = "Passw0rd-1", acceptTerms = true,
        specialization, experienceYears = 4
    };
}
