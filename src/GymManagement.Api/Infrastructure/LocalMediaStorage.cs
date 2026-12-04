using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Infrastructure;

/// <summary>Keeps uploads in wwwroot/uploads.</summary>
public sealed class LocalMediaStorage : IMediaStorage
{
    public const string UrlPrefix = "/uploads/";

    private readonly ILogger<LocalMediaStorage> _logger;

    public LocalMediaStorage(IWebHostEnvironment environment, ILogger<LocalMediaStorage> logger)
    {
        var webRoot = string.IsNullOrWhiteSpace(environment.WebRootPath)
            ? Path.Combine(environment.ContentRootPath, "wwwroot")
            : environment.WebRootPath;
        Directory = Path.Combine(webRoot, "uploads");
        _logger = logger;
    }

    public string Directory { get; }

    public void Delete(string url)
    {
        if (!url.StartsWith(UrlPrefix, StringComparison.OrdinalIgnoreCase)) return;
        var name = url[UrlPrefix.Length..];
        // Only plain file names: nothing outside the uploads folder can be addressed.
        if (name.Length == 0 || name != Path.GetFileName(name)) return;

        try
        {
            File.Delete(Path.Combine(Directory, name));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _logger.LogWarning(ex, "Could not delete replaced upload {Name}", name);
        }
    }
}
