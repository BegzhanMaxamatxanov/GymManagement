using System.Text;
using System.Text.RegularExpressions;
using FluentValidation;
using GymManagementApi.Services;

namespace GymManagementApi.Validators;

public static class AuthValidationRules
{
    private static readonly Regex SixDigitsRegex = new(@"^\d{6}$", RegexOptions.Compiled);

    public static IRuleBuilderOptions<T, string> ValidPersonName<T>(this IRuleBuilder<T, string> rule)
    {
        return rule
            .NotEmpty().WithMessage("Имя обязательно.")
            .MinimumLength(2).WithMessage("Имя должно содержать минимум 2 символа.")
            .MaximumLength(100).WithMessage("Имя не должно превышать 100 символов.");
    }

    public static IRuleBuilderOptions<T, string> ValidAuthEmail<T>(this IRuleBuilder<T, string> rule)
    {
        return rule
            .NotEmpty().WithMessage("Email is required.")
            .EmailAddress().WithMessage("Valid email format is required.")
            .MaximumLength(150);
    }

    public static IRuleBuilderOptions<T, string> ValidPhoneNumber<T>(this IRuleBuilder<T, string> rule)
    {
        return rule
            .NotEmpty().WithMessage("Укажите номер телефона.")
            .Must(p => PhoneNumberHelper.TryNormalize(p, out _))
            .WithMessage("Укажите корректный номер телефона (например, +7 777 123 45 67).");
    }

    public static IRuleBuilderOptions<T, string> ValidAuthPassword<T>(this IRuleBuilder<T, string> rule)
    {
        return rule
            .NotEmpty().WithMessage("Password is required.")
            .MinimumLength(6).WithMessage("Password must be at least 6 characters.")
            .MaximumLength(72).WithMessage("Password must not exceed 72 characters.")
            .Must(p => string.IsNullOrEmpty(p) || Encoding.UTF8.GetByteCount(p) <= 72)
            .WithMessage("Password must not exceed 72 bytes in UTF-8.");
    }

    public static IRuleBuilderOptions<T, string> ValidOtpChallengeToken<T>(this IRuleBuilder<T, string> rule)
    {
        return rule
            .NotEmpty().WithMessage("Сначала запросите код подтверждения на Email.")
            .MaximumLength(128);
    }

    public static IRuleBuilderOptions<T, string> ValidOtpCode<T>(this IRuleBuilder<T, string> rule)
    {
        return rule
            .NotEmpty().WithMessage("Введите 6-значный код подтверждения.")
            .Must(c => !string.IsNullOrWhiteSpace(c) && SixDigitsRegex.IsMatch(c.Trim()))
            .WithMessage("Код должен состоять ровно из 6 цифр.");
    }
}
