using GymManagementApi.Models;

namespace GymManagementApi.Services.Interfaces;

public interface IJwtService
{
    TimeSpan Lifetime { get; }
    string GenerateToken(User user);
}
