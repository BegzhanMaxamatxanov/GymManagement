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
        RuleFor(x => x.PhoneNumber!).ValidPhoneNumber().When(x => !string.IsNullOrWhiteSpace(x.PhoneNumber));
        RuleFor(x => x.Password).ValidNewPassword();
        RuleFor(x => x.Role)
            .Must(r => r is UserRole.Trainer or UserRole.Admin)
            .WithMessage("Через создание сотрудника доступны только роли Trainer или Admin.");
        RuleFor(x => x.Specialization).MaximumLength(100);
        RuleFor(x => x.ExperienceYears).InclusiveBetween(0, 80).WithMessage("Стаж должен быть от 0 до 80 лет.");
        RuleFor(x => x.Bio).MaximumLength(2000);
    }
}
