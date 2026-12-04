using System.Globalization;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;

namespace GymManagementApi.Services.Implementations;

/// <inheritdoc />
public class ProgressService : IProgressService
{
    private const decimal MaxWeightKg = 1000m;
    private static readonly HashSet<string> Lifts = new(StringComparer.Ordinal) { "bench", "squat", "deadlift" };

    private readonly IProgressRepository _progress;
    private readonly IClubClock _clock;

    public ProgressService(IProgressRepository progress, IClubClock clock)
    {
        _progress = progress;
        _clock = clock;
    }

    public async Task<ProgressDto> GetAsync(int userId)
    {
        var dates = await _progress.GetWorkoutDatesAsync(userId, _clock.Today.AddDays(-365));
        var records = await _progress.GetRecordsAsync(userId);
        return new ProgressDto(
            dates.Select(d => d.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture)).ToList(),
            records.ToDictionary(r => r.Lift, r => r.WeightKg));
    }

    public async Task<ProgressDto> MarkTodayAsync(int userId)
    {
        if (!await _progress.HasWorkoutOnAsync(userId, _clock.Today))
        {
            await _progress.AddWorkoutAsync(new WorkoutLog { UserId = userId, Date = _clock.Today, CompletedAt = _clock.UtcNow });
            await _progress.SaveChangesAsync();
        }
        return await GetAsync(userId);
    }

    public async Task<ServiceResult<ProgressDto>> SetRecordAsync(int userId, string lift, SetRecordDto dto)
    {
        var key = (lift ?? string.Empty).Trim().ToLowerInvariant();
        if (!Lifts.Contains(key)) return ServiceResult<ProgressDto>.Failure("Неизвестное упражнение.");
        if (dto.WeightKg is { } w && (w <= 0 || w > MaxWeightKg))
        {
            return ServiceResult<ProgressDto>.Failure($"Вес должен быть больше 0 и не более {MaxWeightKg:0} кг.");
        }

        var record = await _progress.GetRecordAsync(userId, key);
        if (dto.WeightKg is not { } weight)
        {
            if (record != null) _progress.RemoveRecord(record);
        }
        else if (record == null)
        {
            await _progress.AddRecordAsync(new PersonalRecord { UserId = userId, Lift = key, WeightKg = weight, UpdatedAt = _clock.UtcNow });
        }
        else
        {
            record.WeightKg = weight;
            record.UpdatedAt = _clock.UtcNow;
        }

        await _progress.SaveChangesAsync();
        return ServiceResult<ProgressDto>.Success(await GetAsync(userId));
    }
}
