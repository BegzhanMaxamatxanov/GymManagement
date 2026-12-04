using GymManagementApi.Models;

namespace GymManagementApi.Services;

/// <summary>The authenticated caller of a use case.</summary>
public sealed record CurrentUser(int Id, UserRole Role)
{
    public bool IsAdmin => Role == UserRole.Admin;
    public bool IsTrainer => Role == UserRole.Trainer;
    public bool IsClient => Role == UserRole.User;
}
