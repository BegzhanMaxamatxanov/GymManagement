using System.Collections.Concurrent;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.RegularExpressions;
using GymManagementApi;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Npgsql;

namespace GymManagement.Tests;

/// <summary>Keeps every message instead of delivering it.</summary>
public sealed class RecordingEmailSender : IEmailSender
{
    private readonly ConcurrentQueue<EmailMessage> _sent = new();

    public Task SendAsync(EmailMessage message, CancellationToken cancellationToken = default)
    {
        _sent.Enqueue(message);
        return Task.CompletedTask;
    }

    public string LastCode(string email) => _sent
        .Where(m => m.To == email)
        .Select(m => Regex.Match(m.PlainText, @"Код: (\d{6})"))
        .Last(m => m.Success)
        .Groups[1].Value;
}

/// <summary>Accepts every address, so that tests never touch DNS.</summary>
public sealed class AcceptingEmailVerifier : IEmailVerificationService
{
    public Task<EmailVerificationResult> VerifyDeliverableAsync(string normalizedEmail, CancellationToken cancellationToken = default) =>
        Task.FromResult(new EmailVerificationResult(true));
}

/// <summary>An authenticated (or anonymous) caller of the API.</summary>
public sealed record Session(HttpClient Http, int UserId, string Email, string Password)
{
    public Task<(int Status, JsonElement Body)> Get(string url) => Send(HttpMethod.Get, url, null);

    public Task<(int Status, JsonElement Body)> Post(string url, object? body = null) => Send(HttpMethod.Post, url, body);

    public Task<(int Status, JsonElement Body)> Put(string url, object body) => Send(HttpMethod.Put, url, body);

    public Task<(int Status, JsonElement Body)> Patch(string url, object body) => Send(HttpMethod.Patch, url, body);

    public Task<(int Status, JsonElement Body)> Delete(string url, object? body = null) => Send(HttpMethod.Delete, url, body);

    private async Task<(int, JsonElement)> Send(HttpMethod method, string url, object? body)
    {
        using var request = new HttpRequestMessage(method, url);
        if (body != null) request.Content = JsonContent.Create(body);
        using var response = await Http.SendAsync(request);
        var text = await response.Content.ReadAsStringAsync();
        var json = text.Length > 0 && (text[0] is '{' or '[') ? JsonDocument.Parse(text).RootElement.Clone() : default;
        return ((int)response.StatusCode, json);
    }
}

/// <summary>
/// The whole application running against a throwaway PostgreSQL database.
/// Server settings come from TEST_DATABASE (a connection string without a database name).
/// </summary>
public sealed class ClubApp : WebApplicationFactory<Program>, IAsyncLifetime
{
    private static readonly string PostgresServer = Environment.GetEnvironmentVariable("TEST_DATABASE")
        ?? "Host=127.0.0.1;Port=5438;Username=postgres;Password=postgres";

    private readonly string _connection =
        new NpgsqlConnectionStringBuilder(PostgresServer) { Database = $"gymtest_{Guid.NewGuid():N}" }.ConnectionString;

    public RecordingEmailSender Mail { get; } = new();

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.UseSetting("ConnectionStrings:DefaultConnection", _connection);
        builder.UseSetting("Jwt:Key", "integration-tests-jwt-key-0123456789abcdef");
        builder.UseSetting("Otp:Key", "integration-tests-otp-key-0123456789abcdef");
        builder.UseSetting("Seed:DemoData", "true");
        builder.UseSetting("RateLimits:AuthPerMinute", "100000");
        builder.UseSetting("Logging:LogLevel:Default", "Warning");
        builder.ConfigureTestServices(services =>
        {
            services.RemoveAll<IEmailSender>();
            services.AddSingleton<IEmailSender>(Mail);
            services.RemoveAll<IEmailVerificationService>();
            services.AddSingleton<IEmailVerificationService, AcceptingEmailVerifier>();
        });
    }

    public Task InitializeAsync()
    {
        _ = Services; // starts the host: migrations and seeding run here
        return Task.CompletedTask;
    }

    async Task IAsyncLifetime.DisposeAsync()
    {
        using (var scope = Services.CreateScope())
        {
            await scope.ServiceProvider.GetRequiredService<AppDbContext>().Database.EnsureDeletedAsync();
        }
        await base.DisposeAsync();
    }

    public async Task WithDb(Func<AppDbContext, Task> action)
    {
        using var scope = Services.CreateScope();
        await action(scope.ServiceProvider.GetRequiredService<AppDbContext>());
    }

    public Session Anonymous() =>
        new(CreateClient(new WebApplicationFactoryClientOptions { HandleCookies = false }), 0, string.Empty, string.Empty);

    public Session WithToken(string token, int userId, string email, string password)
    {
        var session = Anonymous();
        session.Http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return session with { UserId = userId, Email = email, Password = password };
    }

    public async Task<Session> Login(string email, string password)
    {
        var (status, body) = await Anonymous().Post("/api/auth/login", new { email, password });
        Assert.Equal(200, status);
        if (body.GetProperty("requiresTwoFactor").GetBoolean())
        {
            (status, body) = await Anonymous().Post("/api/auth/verify-login-otp",
                new { challengeToken = body.GetProperty("challengeToken").GetString(), code = Mail.LastCode(email) });
            Assert.Equal(200, status);
        }
        return WithToken(body.GetProperty("token").GetString()!, body.GetProperty("userId").GetInt32(), email, password);
    }

    public Task<Session> Admin() => Login("admin@gym.com", "Admin123!");

    /// <summary>Walks through the three registration steps.</summary>
    public async Task<Session> Register(string password = "Passw0rd-1")
    {
        var email = $"athlete-{Guid.NewGuid():N}@club.dev";
        var anonymous = Anonymous();
        var (status, body) = await anonymous.Post("/api/auth/start-register", new { name = "Test Athlete", email });
        Assert.Equal(200, status);
        (status, body) = await anonymous.Post("/api/auth/verify-register-email",
            new { challengeToken = body.GetProperty("challengeToken").GetString(), code = Mail.LastCode(email) });
        Assert.Equal(200, status);
        (status, body) = await anonymous.Post("/api/auth/complete-register",
            new { registrationToken = body.GetProperty("registrationToken").GetString(), role = "User", password, acceptTerms = true });
        Assert.Equal(200, status);
        return WithToken(body.GetProperty("token").GetString()!, body.GetProperty("userId").GetInt32(), email, password);
    }

    /// <summary>A registered client with money paid at the desk and an active pass.</summary>
    public async Task<(Session Client, Session Admin, int MembershipId)> ClientWithPass(string type = "Monthly")
    {
        var client = await Register();
        var admin = await Admin();
        var (status, body) = await admin.Post("/api/memberships", new { userId = client.UserId, type, payAtReception = true });
        Assert.Equal(201, status);
        return (client, admin, body.GetProperty("id").GetInt32());
    }

    public async Task<int[]> TrainerIds()
    {
        var (_, body) = await Anonymous().Get("/api/trainers");
        return body.EnumerateArray().Select(t => t.GetProperty("id").GetInt32()).ToArray();
    }

    public async Task<string> Day(int offset)
    {
        var (_, body) = await Anonymous().Get("/api/club");
        return DateOnly.Parse(body.GetProperty("today").GetString()!).AddDays(offset).ToString("yyyy-MM-dd");
    }
}

[CollectionDefinition(Name)]
public sealed class ClubCollection : ICollectionFixture<ClubApp>
{
    public const string Name = "club";
}
