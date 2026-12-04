using FluentValidation;
using GymManagementApi.DTOs;

namespace GymManagementApi.Validators;

public class WorkoutExerciseInputValidator : AbstractValidator<WorkoutExerciseInputDto>
{
    public WorkoutExerciseInputValidator()
    {
        RuleFor(x => x.ExerciseId).GreaterThan(0).WithMessage("Выберите упражнение.");
        RuleFor(x => x.Sets)
            .GreaterThan(0).WithMessage("Количество подходов должно быть больше нуля.")
            .LessThanOrEqualTo(100).WithMessage("Подходов не может быть больше 100.");
        RuleFor(x => x.Repetitions)
            .GreaterThan(0).WithMessage("Количество повторений должно быть больше нуля.")
            .LessThanOrEqualTo(1000).WithMessage("Повторений не может быть больше 1000.");
    }
}
