using FluentValidation;
using GymManagementApi.DTOs;

namespace GymManagementApi.Validators;

public class UpdateExerciseValidator : AbstractValidator<UpdateExerciseDto>
{
    public UpdateExerciseValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Укажите название упражнения.").MaximumLength(100);
        RuleFor(x => x.Description).NotEmpty().WithMessage("Укажите описание.").MaximumLength(500);
        RuleFor(x => x.MuscleGroup).NotEmpty().WithMessage("Укажите группу мышц.").MaximumLength(50);
    }
}
