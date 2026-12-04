using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Services;

namespace GymManagementApi.Validators;

public class StartRegisterValidator : AbstractValidator<StartRegisterDto>
{
    public StartRegisterValidator()
    {
        RuleFor(x => x.Name).ValidPersonName();
        RuleFor(x => x.Email).ValidAuthEmail();
    }
}

public class VerifyRegisterEmailValidator : AbstractValidator<VerifyRegisterEmailDto>
{
    public VerifyRegisterEmailValidator()
    {
        RuleFor(x => x.ChallengeToken)
            .NotEmpty().WithMessage("Сессия подтверждения не найдена. Запросите код заново.")
            .MaximumLength(128);
        RuleFor(x => x.Code).ValidOtpCode();
    }
}

public class CompleteRegisterValidator : AbstractValidator<CompleteRegisterDto>
{
    public CompleteRegisterValidator()
    {
        RuleFor(x => x.RegistrationToken)
            .NotEmpty().WithMessage("Сессия регистрации не найдена. Подтвердите Email заново.")
            .MaximumLength(128);

        RuleFor(x => x.Role)
            .Must(r => r == UserRole.User || r == UserRole.Trainer)
            .WithMessage("На этом шаге можно выбрать только роль Атлет или Тренер.");

        RuleFor(x => x.Password).ValidAuthPassword();

        When(x => x.Role == UserRole.Trainer, () =>
        {
            RuleFor(x => x.InviteCode)
                .MaximumLength(64).When(x => !string.IsNullOrEmpty(x.InviteCode));
            RuleFor(x => x)
                .Must(x => TrainerActivityCatalog.TryResolve(x.ActivityType, x.Specialization, out _, out _))
                .WithMessage("Выберите вид деятельности тренера из списка.");
            RuleFor(x => x.ExperienceYears)
                .NotNull().WithMessage("Укажите стаж тренера (в годах).")
                .InclusiveBetween(0, 60).WithMessage("Стаж тренера должен быть от 0 до 60 лет.");
            RuleFor(x => x.Bio)
                .MaximumLength(2000).When(x => !string.IsNullOrEmpty(x.Bio));
        });
    }
}
