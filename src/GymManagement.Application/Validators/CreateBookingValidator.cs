using System.Globalization;
using FluentValidation;
using GymManagementApi.DTOs;

namespace GymManagementApi.Validators;

public class CreateBookingValidator : AbstractValidator<CreateBookingDto>
{
    public CreateBookingValidator()
    {
        RuleFor(x => x.TrainerId)
            .GreaterThan(0).WithMessage("TrainerId must be greater than 0.");

        RuleFor(x => x.SessionDate)
            .NotEmpty().WithMessage("Дата тренировки обязательна.")
            .Matches(@"^\d{4}-\d{2}-\d{2}$").WithMessage("Дата должна быть в формате YYYY-MM-DD.")
            .Must(BeValidCurrentOrFutureDate).WithMessage("Нельзя записаться на прошедшую дату.");

        RuleFor(x => x.TimeSlot)
            .NotEmpty().WithMessage("Время тренировки обязательно.")
            .Matches(@"^([01]\d|2[0-3]):[0-5]\d$").WithMessage("Время должно быть в формате HH:MM.");

        RuleFor(x => x.SessionType)
            .MaximumLength(50).WithMessage("Тип сессии не должен превышать 50 символов.");

        RuleFor(x => x.Notes)
            .MaximumLength(500).WithMessage("Комментарий не должен превышать 500 символов.");
    }

    private static bool BeValidCurrentOrFutureDate(string? date)
    {
        if (string.IsNullOrWhiteSpace(date)) return false;
        if (!DateOnly.TryParseExact(date.Trim(), "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed))
        {
            return false;
        }
        return parsed >= DateOnly.FromDateTime(DateTime.UtcNow);
    }
}
