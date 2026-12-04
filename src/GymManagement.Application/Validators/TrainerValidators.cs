using FluentValidation;
using GymManagementApi.DTOs;

namespace GymManagementApi.Validators;

public class CreateTrainerValidator : AbstractValidator<CreateTrainerDto>
{
    public CreateTrainerValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Укажите имя тренера.").MaximumLength(100);
        RuleFor(x => x.Specialization).NotEmpty().WithMessage("Укажите специализацию.").MaximumLength(100);
        RuleFor(x => x.ExperienceYears).InclusiveBetween(0, 80).WithMessage("Стаж должен быть от 0 до 80 лет.");
        RuleFor(x => x.Bio).MaximumLength(2000).WithMessage("Описание не должно превышать 2000 символов.");
    }
}

public class UpdateTrainerValidator : AbstractValidator<UpdateTrainerDto>
{
    public UpdateTrainerValidator()
    {
        Include(new CreateTrainerValidator());
    }
}

public class UpdateTrainerProfileValidator : AbstractValidator<UpdateTrainerProfileDto>
{
    public UpdateTrainerProfileValidator()
    {
        RuleFor(x => x.Specialization).NotEmpty().WithMessage("Укажите специализацию.").MaximumLength(100);
        RuleFor(x => x.ExperienceYears).InclusiveBetween(0, 80).WithMessage("Стаж должен быть от 0 до 80 лет.");
        RuleFor(x => x.Bio).MaximumLength(2000).WithMessage("Описание не должно превышать 2000 символов.");
    }
}
