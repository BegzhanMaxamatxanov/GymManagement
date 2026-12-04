using FluentValidation;
using GymManagementApi.DTOs;

namespace GymManagementApi.Validators;

public class VerifyLoginOtpValidator : AbstractValidator<VerifyLoginOtpDto>
{
    public VerifyLoginOtpValidator()
    {
        RuleFor(x => x.ChallengeToken).NotEmpty().MaximumLength(128);
        RuleFor(x => x.Code).ValidOtpCode();
    }
}
