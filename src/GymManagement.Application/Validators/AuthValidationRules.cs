using System.Text;
using System.Text.RegularExpressions;
using FluentValidation;
using GymManagementApi.Services;

namespace GymManagementApi.Validators;

public static class AuthValidationRules
{
    public const int MinPasswordLength = 8;
    private static readonly Regex SixDigitsRegex = new(@"^\d{6}$", RegexOptions.Compiled);

    public static IRuleBuilderOptions<T, string> ValidPersonName<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty().WithMessage("Имя обязательно.")
        .MinimumLength(2).WithMessage("Имя должно содержать минимум 2 символа.")
        .MaximumLength(100).WithMessage("Имя не должно превышать 100 символов.");

    public static IRuleBuilderOptions<T, string> ValidAuthEmail<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty().WithMessage("Укажите Email.")
        .EmailAddress().WithMessage("Укажите корректный Email.")
        .MaximumLength(150).WithMessage("Email не должен превышать 150 символов.");

    public static IRuleBuilderOptions<T, string> ValidPhoneNumber<T>(this IRuleBuilder<T, string> rule) => rule
        .Must(p => PhoneNumberHelper.TryNormalize(p, out _))
        .WithMessage("Укажите корректный номер телефона (например, +7 777 123 45 67).");

    public static IRuleBuilderOptions<T, string> ValidNewPassword<T>(this IRuleBuilder<T, string> rule) => rule
        .NotEmpty().WithMessage("Укажите пароль.")
        .MinimumLength(MinPasswordLength).WithMessage($"Пароль должен содержать минимум {MinPasswordLength} символов.")
        .Must(p => string.IsNullOrEmpty(p) || Encoding.UTF8.GetByteCount(p) <= 72)
        .WithMessage("Пароль не должен превышать 72 байта.");

    public static IRuleBuilderOptions<T, string> ValidOtpCode<T>(this IRuleBuilder<T, string> rule) => rule
        .Must(c => !string.IsNullOrWhiteSpace(c) && SixDigitsRegex.IsMatch(c.Trim()))
        .WithMessage("Код должен состоять ровно из 6 цифр.");
}
