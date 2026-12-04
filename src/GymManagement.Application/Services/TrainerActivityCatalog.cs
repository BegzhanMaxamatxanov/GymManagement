using GymManagementApi.DTOs;
using GymManagementApi.Models;

namespace GymManagementApi.Services;

/// <summary>
/// Single source of truth for predefined trainer activity directions (enum-backed list).
/// </summary>
public static class TrainerActivityCatalog
{
    private sealed record Entry(
        TrainerActivityType Activity,
        string LabelRu,
        string LabelEn,
        string[] Aliases);

    private static readonly Entry[] Entries =
    {
        new(TrainerActivityType.StrengthAndConditioning, "Силовой тренинг и бодибилдинг", "Strength & Conditioning", new[] { "Strength & Hypertrophy", "Bodybuilding" }),
        new(TrainerActivityType.CrossFitAndFunctional, "Кроссфит и функциональный тренинг", "CrossFit & Functional Training", new[] { "CrossFit", "Функциональный тренинг", "Кроссфит и ОФП" }),
        new(TrainerActivityType.CardioAndHyrox, "Кардио и HYROX", "Cardio & HYROX", new[] { "Cardio", "HYROX" }),
        new(TrainerActivityType.WeightLossAndFitness, "Похудение и фитнес", "Weight Loss & Fitness", new[] { "Weight Loss", "Fat Loss" }),
        new(TrainerActivityType.BoxingAndMartialArts, "Бокс и единоборства", "Boxing & Martial Arts", new[] { "Boxing", "Boxing & Cardio", "Бокс", "MMA" }),
        new(TrainerActivityType.YogaAndStretching, "Йога, пилатес и растяжка", "Yoga, Pilates & Stretching", new[] { "Yoga", "Pilates", "Stretching", "Йога", "Растяжка" }),
        new(TrainerActivityType.Powerlifting, "Пауэрлифтинг и тяжёлая атлетика", "Powerlifting & Weightlifting", new[] { "Powerlifting", "Weightlifting", "Пауэрлифтинг" }),
        new(TrainerActivityType.RehabilitationAndMobility, "Реабилитация и ЛФК", "Rehabilitation & Mobility", new[] { "Rehab", "Mobility", "ЛФК", "Реабилитация" }),
        new(TrainerActivityType.SwimmingAndAqua, "Плавание и аквафитнес", "Swimming & Aqua Fitness", new[] { "Swimming", "Плавание" }),
        new(TrainerActivityType.GroupPrograms, "Групповые программы", "Group Programs", new[] { "Group Fitness", "Group" })
    };

    private static readonly IReadOnlyList<TrainerActivityOptionDto> Options = Entries
        .Select(e => new TrainerActivityOptionDto(e.Activity.ToString(), e.LabelRu, e.LabelEn))
        .ToArray();

    public static IReadOnlyList<TrainerActivityOptionDto> GetAll() => Options;

    public static bool TryResolve(
        TrainerActivityType? activity,
        string? specialization,
        out TrainerActivityType resolved,
        out string displayRu)
    {
        if (activity.HasValue && Enum.IsDefined(typeof(TrainerActivityType), activity.Value))
        {
            var matchByEnum = Entries.First(e => e.Activity == activity.Value);
            resolved = matchByEnum.Activity;
            displayRu = matchByEnum.LabelRu;
            return true;
        }

        var trimmed = (specialization ?? string.Empty).Trim();
        if (!string.IsNullOrEmpty(trimmed))
        {
            if (Enum.TryParse<TrainerActivityType>(trimmed, ignoreCase: true, out var parsed)
                && Enum.IsDefined(typeof(TrainerActivityType), parsed))
            {
                var match = Entries.First(e => e.Activity == parsed);
                resolved = match.Activity;
                displayRu = match.LabelRu;
                return true;
            }

            foreach (var entry in Entries)
            {
                if (string.Equals(entry.LabelRu, trimmed, StringComparison.OrdinalIgnoreCase)
                    || string.Equals(entry.LabelEn, trimmed, StringComparison.OrdinalIgnoreCase)
                    || entry.Aliases.Any(a => string.Equals(a, trimmed, StringComparison.OrdinalIgnoreCase)))
                {
                    resolved = entry.Activity;
                    displayRu = entry.LabelRu;
                    return true;
                }
            }
        }

        resolved = default;
        displayRu = string.Empty;
        return false;
    }
}
