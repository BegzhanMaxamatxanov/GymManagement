using FluentValidation;
using GymManagementApi.DTOs;

namespace GymManagementApi.Validators;

public class CreateBookingValidator : AbstractValidator<CreateBookingDto>
{
    public CreateBookingValidator()
    {
        RuleFor(x => x.TrainerId).GreaterThan(0).WithMessage("Выберите тренера.");
        RuleFor(x => x.SessionDate).NotEmpty().WithMessage("Дата тренировки обязательна.");
        RuleFor(x => x.TimeSlot).NotEmpty().WithMessage("Время тренировки обязательно.");
        RuleFor(x => x.SessionType).MaximumLength(50).WithMessage("Тип тренировки не должен превышать 50 символов.");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Комментарий не должен превышать 500 символов.");
    }
}

public class RescheduleBookingValidator : AbstractValidator<RescheduleBookingDto>
{
    public RescheduleBookingValidator()
    {
        RuleFor(x => x.SessionDate).NotEmpty().WithMessage("Дата тренировки обязательна.");
        RuleFor(x => x.TimeSlot).NotEmpty().WithMessage("Время тренировки обязательно.");
        RuleFor(x => x.Notes).MaximumLength(500).WithMessage("Комментарий не должен превышать 500 символов.");
    }
}
