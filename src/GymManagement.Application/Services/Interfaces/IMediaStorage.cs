namespace GymManagementApi.Services.Interfaces;

/// <summary>Storage of files uploaded through the club's API.</summary>
public interface IMediaStorage
{
    /// <summary>Removes an uploaded file; values that are not uploads are ignored.</summary>
    void Delete(string url);
}

public interface IMediaCleanup
{
    /// <summary>Deletes a replaced upload once no exercise or coach refers to it. Call after saving.</summary>
    Task ReleaseAsync(string? previousUrl, string? currentUrl = null);
}
