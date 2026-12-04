using GymManagementApi.Options;
using Microsoft.Extensions.Options;

namespace GymManagementApi.Services;

/// <summary>Current time as seen by the club.</summary>
public interface IClubClock
{
    DateTime UtcNow { get; }

    /// <summary>Wall-clock time in the club's time zone.</summary>
    DateTime LocalNow { get; }

    DateOnly Today { get; }

    /// <summary>Converts a club-local date and time to UTC.</summary>
    DateTime ToUtc(DateOnly date, TimeOnly time);
}

/// <inheritdoc />
public sealed class ClubClock : IClubClock
{
    private readonly TimeProvider _time;
    private readonly TimeZoneInfo _zone;

    public ClubClock(TimeProvider time, IOptions<ClubOptions> options)
    {
        _time = time;
        _zone = TimeZoneInfo.FindSystemTimeZoneById(options.Value.TimeZoneId);
    }

    public DateTime UtcNow => _time.GetUtcNow().UtcDateTime;

    public DateTime LocalNow => TimeZoneInfo.ConvertTimeFromUtc(UtcNow, _zone);

    public DateOnly Today => DateOnly.FromDateTime(LocalNow);

    public DateTime ToUtc(DateOnly date, TimeOnly time) =>
        TimeZoneInfo.ConvertTimeToUtc(date.ToDateTime(time, DateTimeKind.Unspecified), _zone);
}
