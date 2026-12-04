using System.Text.Json.Serialization;
using GymManagementApi;
using GymManagementApi.DTOs;
using GymManagementApi.Infrastructure;
using GymManagementApi.Services;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;

var builder = WebApplication.CreateBuilder(args);
builder.EnsureSecrets();
builder.AddClubServices();
builder.AddClubAuthentication();
builder.Services.AddClubRateLimiting();

builder.Services.AddControllers()
    .AddJsonOptions(options => options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter()));

builder.Services.Configure<ApiBehaviorOptions>(options =>
{
    options.InvalidModelStateResponseFactory = context =>
    {
        var errors = context.ModelState
            .Where(e => e.Value?.Errors.Count > 0)
            .ToDictionary(e => e.Key, e => e.Value!.Errors.Select(x => x.ErrorMessage).ToArray());
        return new BadRequestObjectResult(new ErrorResponse(
            StatusCodes.Status400BadRequest, "Проверьте правильность заполнения полей.", errors));
    };
});

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>();

builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "GymManagementApi", Version = "v1", Description = "Gym Management REST API" });
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Enter token directly.",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "Bearer",
        BearerFormat = "JWT"
    });
    var schemeReference = new OpenApiSecuritySchemeReference("Bearer");
    c.AddSecurityRequirement(_ => new OpenApiSecurityRequirement { { schemeReference, new List<string>() } });
});

var app = builder.Build();

app.UseSecurityHeaders();
app.UseClubErrorHandling();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI(c =>
    {
        c.SwaggerEndpoint("/swagger/v1/swagger.json", "GymManagementApi v1");
        c.RoutePrefix = "swagger";
    });
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseDefaultFiles();
// The frontend files are not fingerprinted: browsers revalidate (ETag) so a deploy is picked up immediately.
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = ctx => ctx.Context.Response.Headers.CacheControl = "no-cache"
});

app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllers();
app.MapHealthChecks("/health");

// The schema must be current before the first request; any failure stops the start-up.
using (var scope = app.Services.CreateScope())
{
    var services = scope.ServiceProvider;
    var logger = services.GetRequiredService<ILogger<Program>>();
    var db = services.GetRequiredService<AppDbContext>();
    var configuration = services.GetRequiredService<IConfiguration>();

    await DatabaseInitializer.MigrateAsync(db, logger);
    await DataSeeder.SeedAsync(db, new SeedOptions(
        configuration.GetValue("Seed:DemoData", app.Environment.IsDevelopment()),
        configuration["Bootstrap:AdminEmail"],
        configuration["Bootstrap:AdminPassword"],
        services.GetRequiredService<IClubClock>().Today), logger);
}

await app.RunAsync();
