using FluentValidation;
using GymManagementApi.DTOs;

namespace GymManagementApi.Validators;

public class CreateMembershipValidator : AbstractValidator<CreateMembershipDto>
{
    public CreateMembershipValidator()
    {
        RuleFor(x => x.UserId).GreaterThan(0).WithMessage("Укажите клиента.");
        RuleFor(x => x.Type).IsInEnum().WithMessage("Укажите тариф (Monthly, Quarterly, Yearly).");
    }
}

public class UpdateMembershipValidator : AbstractValidator<UpdateMembershipDto>
{
    public UpdateMembershipValidator()
    {
        RuleFor(x => x.StartDate).NotEmpty().WithMessage("Укажите дату начала.");
        RuleFor(x => x.EndDate)
            .NotEmpty().WithMessage("Укажите дату окончания.")
            .GreaterThan(x => x.StartDate).WithMessage("Дата окончания должна быть позже даты начала.");
        RuleFor(x => x.Type).IsInEnum().WithMessage("Укажите тариф.");
        RuleFor(x => x.Status).IsInEnum().WithMessage("Укажите статус.");
    }
}

public class UpdateTariffValidator : AbstractValidator<UpdateTariffDto>
{
    public UpdateTariffValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Укажите название тарифа.").MaximumLength(50);
        RuleFor(x => x.Price)
            .InclusiveBetween(1m, 100_000m).WithMessage("Цена должна быть от 1 до 100 000.")
            .Must(p => decimal.Round(p, 2) == p).WithMessage("Не более 2 знаков после запятой.");
    }
}
