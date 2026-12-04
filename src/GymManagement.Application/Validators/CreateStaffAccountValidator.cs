using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;

namespace GymManagementApi.Validators;

public class CreateStaffAccountValidator : AbstractValidator<CreateStaffAccountDto>
{
    public CreateStaffAccountValidator()
    {
        RuleFor(x => x.Name).ValidPersonName();
        RuleFor(x => x.Email).ValidAuthEmail();
        When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber), () =>
        {
            RuleFor(x => x.PhoneNumber!).ValidPhoneNumber();
        });
        RuleFor(x => x.Password).ValidAuthPassword();
        RuleFor(x => x.Role)
            .Must(r => r == UserRole.Trainer || r == UserRole.Admin)
            .WithMessage("Через создание сотрудника доступны только роли Trainer или Admin.");
        RuleFor(x => x.Specialization)
            .MaximumLength(100).When(x => !string.IsNullOrEmpty(x.Specialization));
        RuleFor(x => x.ExperienceYears)
            .InclusiveBetween(0, 80).WithMessage("Стаж должен быть от 0 до 80 лет.");
        RuleFor(x => x.Bio)
            .MaximumLength(2000).When(x => !string.IsNullOrEmpty(x.Bio));
    }
}
