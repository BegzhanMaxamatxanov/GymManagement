using FluentValidation;
using GymManagementApi.DTOs;

namespace GymManagementApi.Validators;

public class CreateWorkoutPlanValidator : AbstractValidator<CreateWorkoutPlanDto>
{
    public CreateWorkoutPlanValidator()
    {
        RuleFor(x => x.Name).NotEmpty().WithMessage("Укажите название программы.").MaximumLength(100);
        RuleFor(x => x.Description).NotEmpty().WithMessage("Укажите описание.").MaximumLength(500);
        RuleFor(x => x.TrainerId).GreaterThan(0).WithMessage("Выберите тренера.");
        RuleFor(x => x.Exercises)
            .NotEmpty().WithMessage("Добавьте хотя бы одно упражнение.")
            .Must(e => e != null && e.Select(x => x.ExerciseId).Distinct().Count() == e.Count)
            .WithMessage("Нельзя добавить одно упражнение дважды.");

        RuleForEach(x => x.Exercises).SetValidator(new WorkoutExerciseInputValidator());
    }
}
