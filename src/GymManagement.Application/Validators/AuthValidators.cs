using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;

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
        RuleFor(x => x.ChallengeToken).NotEmpty().WithMessage("Запросите код заново.").MaximumLength(128);
        RuleFor(x => x.Code).ValidOtpCode();
    }
}

public class CompleteRegisterValidator : AbstractValidator<CompleteRegisterDto>
{
    public CompleteRegisterValidator()
    {
        RuleFor(x => x.RegistrationToken).NotEmpty().WithMessage("Подтвердите Email заново.").MaximumLength(128);
        RuleFor(x => x.Role)
            .Must(r => r is UserRole.User or UserRole.Trainer)
            .WithMessage("Можно выбрать только роль Атлет или Тренер.");
        RuleFor(x => x.Password).ValidNewPassword();
        RuleFor(x => x.AcceptTerms)
            .Equal(true).WithMessage("Примите условия клуба и обработку данных и подтвердите, что вам есть 16 лет.");
        RuleFor(x => x.PhoneNumber!).ValidPhoneNumber().When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));

        When(x => x.Role == UserRole.Trainer, () =>
        {
            RuleFor(x => x.InviteCode).MaximumLength(64);
            RuleFor(x => x.Specialization).NotEmpty().WithMessage("Укажите специализацию тренера.").MaximumLength(100);
            RuleFor(x => x.ExperienceYears)
                .NotNull().WithMessage("Укажите стаж тренера в годах.")
                .InclusiveBetween(0, 60).WithMessage("Стаж тренера должен быть от 0 до 60 лет.");
            RuleFor(x => x.Bio).MaximumLength(2000);
        });
    }
}

public class LoginValidator : AbstractValidator<LoginDto>
{
    public LoginValidator()
    {
        RuleFor(x => x.Email).ValidAuthEmail();
        RuleFor(x => x.Password).NotEmpty().WithMessage("Укажите пароль.").MaximumLength(200);
        RuleFor(x => x.ExpectedRole).IsInEnum();
    }
}

public class VerifyLoginOtpValidator : AbstractValidator<VerifyLoginOtpDto>
{
    public VerifyLoginOtpValidator()
    {
        RuleFor(x => x.ChallengeToken).NotEmpty().WithMessage("Войдите заново.").MaximumLength(128);
        RuleFor(x => x.Code).ValidOtpCode();
    }
}

public class ResetPasswordValidator : AbstractValidator<ResetPasswordDto>
{
    public ResetPasswordValidator()
    {
        RuleFor(x => x.ChallengeToken).NotEmpty().WithMessage("Запросите код заново.").MaximumLength(128);
        RuleFor(x => x.Code).ValidOtpCode();
        RuleFor(x => x.NewPassword).ValidNewPassword();
    }
}

public class UpdateProfileValidator : AbstractValidator<UpdateProfileDto>
{
    public UpdateProfileValidator()
    {
        RuleFor(x => x.Name).ValidPersonName();
        RuleFor(x => x.PhoneNumber!).ValidPhoneNumber().When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.NewPassword!).ValidNewPassword().When(x => !string.IsNullOrEmpty(x.NewPassword));
    }
}
