using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;

namespace GymManagementApi.Services;

/// <summary>Keeps coach cards in step with coach accounts.</summary>
public static class TrainerCards
{
    public const string DefaultSpecialization = "Personal Training & Strength";

    /// <summary>Restores the account's card or creates one. The caller saves changes.</summary>
    public static async Task EnsureAsync(
        ITrainerRepository trainers, User user, string? specialization, int experienceYears, string? bio, string? imageUrl = null)
    {
        var card = await trainers.GetByUserIdTrackingAsync(user.Id);
        if (card != null)
        {
            card.IsArchived = false;
            return;
        }

        await trainers.AddAsync(new Trainer
        {
            Name = user.Name,
            UserId = user.Id,
            Specialization = string.IsNullOrWhiteSpace(specialization) ? DefaultSpecialization : specialization.Trim(),
            ExperienceYears = Math.Max(0, experienceYears),
            Bio = bio?.Trim() ?? string.Empty,
            ImageUrl = imageUrl?.Trim() ?? string.Empty
        });
    }
}
