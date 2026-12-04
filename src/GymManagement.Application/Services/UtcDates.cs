namespace GymManagementApi.Services;

/// <summary>Normalizes timestamps received from clients.</summary>
public static class UtcDates
{
    /// <summary>Values without an offset are treated as UTC.</summary>
    public static DateTime Normalize(DateTime value) => value.Kind switch
    {
        DateTimeKind.Utc => value,
        DateTimeKind.Local => value.ToUniversalTime(),
        _ => DateTime.SpecifyKind(value, DateTimeKind.Utc)
    };
}
