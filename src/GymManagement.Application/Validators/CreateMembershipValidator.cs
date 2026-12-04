using FluentValidation;
using GymManagementApi.DTOs;

namespace GymManagementApi.Validators;

public class CreateMembershipValidator : AbstractValidator<CreateMembershipDto>
{
    public CreateMembershipValidator()
    {
        RuleFor(x => x.UserId).GreaterThan(0).WithMessage("UserId must be greater than 0.");
        RuleFor(x => x.EndDate)
            .GreaterThan(x => x.StartDate)
            .When(x => x.EndDate != default && x.StartDate != default)
            .WithMessage("EndDate must be after StartDate.");
        RuleFor(x => x.Type).IsInEnum().WithMessage("Valid membership type is required (Monthly, Quarterly, Yearly).");
    }
}
