using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Services.Implementations;

/// <inheritdoc />
public class MediaCleanup : IMediaCleanup
{
    private readonly IMediaStorage _storage;
    private readonly IExerciseRepository _exercises;
    private readonly ITrainerRepository _trainers;

    public MediaCleanup(IMediaStorage storage, IExerciseRepository exercises, ITrainerRepository trainers)
    {
        _storage = storage;
        _exercises = exercises;
        _trainers = trainers;
    }

    public async Task ReleaseAsync(string? previousUrl, string? currentUrl = null)
    {
        if (string.IsNullOrWhiteSpace(previousUrl) || previousUrl == currentUrl
            || !previousUrl.StartsWith("/uploads/", StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        if (await _exercises.IsImageUsedAsync(previousUrl)) return;
        if ((await _trainers.GetAllAsync(includeArchived: true)).Any(t => t.ImageUrl == previousUrl)) return;
        _storage.Delete(previousUrl);
    }
}
