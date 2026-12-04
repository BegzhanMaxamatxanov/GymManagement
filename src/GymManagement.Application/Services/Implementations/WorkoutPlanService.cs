using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

public class WorkoutPlanService : IWorkoutPlanService
{
    private readonly IWorkoutPlanRepository _planRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly IExerciseRepository _exerciseRepository;
    private readonly IUserRepository _userRepository;
    private readonly IValidator<CreateWorkoutPlanDto> _createValidator;
    private readonly IValidator<UpdateWorkoutPlanDto> _updateValidator;

    public WorkoutPlanService(
        IWorkoutPlanRepository planRepository,
        ITrainerRepository trainerRepository,
        IExerciseRepository exerciseRepository,
        IUserRepository userRepository,
        IValidator<CreateWorkoutPlanDto> createValidator,
        IValidator<UpdateWorkoutPlanDto> updateValidator)
    {
        _planRepository = planRepository;
        _trainerRepository = trainerRepository;
        _exerciseRepository = exerciseRepository;
        _userRepository = userRepository;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<IEnumerable<WorkoutPlanDto>> GetAllAsync()
    {
        var plans = await _planRepository.GetAllAsync();
        return plans.Select(MapToDto);
    }

    public async Task<ServiceResult<WorkoutPlanDto>> GetByIdAsync(int id)
    {
        var plan = await _planRepository.GetByIdAsync(id);
        if (plan == null)
        {
            return ServiceResult<WorkoutPlanDto>.Failure($"WorkoutPlan with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        return ServiceResult<WorkoutPlanDto>.Success(MapToDto(plan));
    }

    public async Task<ServiceResult<WorkoutPlanDto>> CreateAsync(CreateWorkoutPlanDto dto, int currentUserId, string currentUserRole)
    {
        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors[0].ErrorMessage;
            return ServiceResult<WorkoutPlanDto>.Failure(firstError, StatusCodes.Status400BadRequest, validation.ToDictionary());
        }

        if (currentUserRole == nameof(UserRole.Trainer))
        {
            var linkedTrainer = await ResolveTrainerForUserAsync(currentUserId);
            if (linkedTrainer == null)
            {
                return ServiceResult<WorkoutPlanDto>.Failure("Профиль тренера не привязан к вашему аккаунту.", StatusCodes.Status403Forbidden);
            }
            if (dto.TrainerId != linkedTrainer.Id)
            {
                return ServiceResult<WorkoutPlanDto>.Failure("Тренер может создавать программы только от своего имени.", StatusCodes.Status403Forbidden);
            }
        }

        var trainer = await _trainerRepository.GetByIdAsync(dto.TrainerId);
        if (trainer == null)
        {
            return ServiceResult<WorkoutPlanDto>.Failure($"Trainer with ID '{dto.TrainerId}' was not found.", StatusCodes.Status404NotFound);
        }

        var requestedExerciseIds = dto.Exercises.Select(e => e.ExerciseId).Distinct().ToList();
        if (requestedExerciseIds.Count != dto.Exercises.Count)
        {
            return ServiceResult<WorkoutPlanDto>.Failure(
                "Нельзя добавить одно упражнение дважды в одну программу.",
                StatusCodes.Status400BadRequest);
        }
        var existingCount = await _exerciseRepository.CountByIdsAsync(requestedExerciseIds);
        if (existingCount != requestedExerciseIds.Count)
        {
            return ServiceResult<WorkoutPlanDto>.Failure("One or more exercises specified were not found.", StatusCodes.Status404NotFound);
        }

        var workoutPlan = new WorkoutPlan
        {
            Name = dto.Name.Trim(),
            Description = dto.Description.Trim(),
            TrainerId = dto.TrainerId,
            CreatedAt = DateTime.UtcNow
        };

        foreach (var ex in dto.Exercises)
        {
            workoutPlan.WorkoutExercises.Add(new WorkoutExercise
            {
                ExerciseId = ex.ExerciseId,
                Sets = ex.Sets,
                Repetitions = ex.Repetitions
            });
        }

        await _planRepository.AddAsync(workoutPlan);
        await _planRepository.SaveChangesAsync();

        var fresh = await _planRepository.GetByIdAsync(workoutPlan.Id);
        return ServiceResult<WorkoutPlanDto>.Success(MapToDto(fresh!), StatusCodes.Status201Created);
    }

    public async Task<ServiceResult<WorkoutPlanDto>> UpdateAsync(int id, UpdateWorkoutPlanDto dto, int currentUserId, string currentUserRole)
    {
        var validation = await _updateValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors[0].ErrorMessage;
            return ServiceResult<WorkoutPlanDto>.Failure(firstError, StatusCodes.Status400BadRequest, validation.ToDictionary());
        }

        var plan = await _planRepository.GetByIdForUpdateAsync(id);
        if (plan == null)
        {
            return ServiceResult<WorkoutPlanDto>.Failure($"WorkoutPlan with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        if (currentUserRole == nameof(UserRole.Trainer))
        {
            var linkedTrainer = await ResolveTrainerForUserAsync(currentUserId);
            if (linkedTrainer == null || plan.TrainerId != linkedTrainer.Id)
            {
                return ServiceResult<WorkoutPlanDto>.Failure("Вы можете редактировать только свои программы тренировок.", StatusCodes.Status403Forbidden);
            }
        }

        var requestedExerciseIds = dto.Exercises.Select(e => e.ExerciseId).Distinct().ToList();
        if (requestedExerciseIds.Count != dto.Exercises.Count)
        {
            return ServiceResult<WorkoutPlanDto>.Failure(
                "Нельзя добавить одно упражнение дважды в одну программу.",
                StatusCodes.Status400BadRequest);
        }
        var existingCount = await _exerciseRepository.CountByIdsAsync(requestedExerciseIds);
        if (existingCount != requestedExerciseIds.Count)
        {
            return ServiceResult<WorkoutPlanDto>.Failure("One or more exercises specified were not found.", StatusCodes.Status404NotFound);
        }

        plan.Name = dto.Name.Trim();
        plan.Description = dto.Description.Trim();

        var desiredByExId = dto.Exercises.ToDictionary(e => e.ExerciseId);
        plan.WorkoutExercises.RemoveAll(we => !desiredByExId.ContainsKey(we.ExerciseId));

        foreach (var existing in plan.WorkoutExercises)
        {
            var input = desiredByExId[existing.ExerciseId];
            existing.Sets = input.Sets;
            existing.Repetitions = input.Repetitions;
        }

        var existingIds = plan.WorkoutExercises.Select(we => we.ExerciseId).ToHashSet();
        foreach (var ex in dto.Exercises)
        {
            if (!existingIds.Contains(ex.ExerciseId))
            {
                plan.WorkoutExercises.Add(new WorkoutExercise
                {
                    WorkoutPlanId = plan.Id,
                    ExerciseId = ex.ExerciseId,
                    Sets = ex.Sets,
                    Repetitions = ex.Repetitions
                });
            }
        }

        await _planRepository.SaveChangesAsync();

        var fresh = await _planRepository.GetByIdAsync(plan.Id);
        return ServiceResult<WorkoutPlanDto>.Success(MapToDto(fresh!));
    }

    public async Task<ServiceResult> DeleteAsync(int id, int currentUserId, string currentUserRole)
    {
        var plan = await _planRepository.GetByIdForUpdateAsync(id);
        if (plan == null)
        {
            return ServiceResult.Failure($"WorkoutPlan with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        if (currentUserRole == nameof(UserRole.Trainer))
        {
            var linkedTrainer = await ResolveTrainerForUserAsync(currentUserId);
            if (linkedTrainer == null || plan.TrainerId != linkedTrainer.Id)
            {
                return ServiceResult.Failure("Вы можете удалять только свои программы тренировок.", StatusCodes.Status403Forbidden);
            }
        }

        await _planRepository.DeleteAsync(plan);
        await _planRepository.SaveChangesAsync();

        return ServiceResult.Ok("Workout plan deleted successfully.");
    }

    private async Task<Trainer?> ResolveTrainerForUserAsync(int currentUserId)
    {
        var byUserId = await _trainerRepository.GetByUserIdAsync(currentUserId);
        if (byUserId != null) return byUserId;

        var user = await _userRepository.GetByIdAsync(currentUserId);
        if (user == null || string.IsNullOrWhiteSpace(user.Name)) return null;

        return await _trainerRepository.GetByNameAsync(user.Name);
    }

    private static WorkoutPlanDto MapToDto(WorkoutPlan wp) => new()
    {
        Id = wp.Id,
        Name = wp.Name,
        Description = wp.Description,
        TrainerId = wp.TrainerId,
        TrainerName = wp.Trainer?.Name ?? string.Empty,
        CreatedAt = wp.CreatedAt,
        Exercises = wp.WorkoutExercises.Select(we => new WorkoutExerciseItemDto
        {
            ExerciseId = we.ExerciseId,
            ExerciseName = we.Exercise?.Name ?? string.Empty,
            Sets = we.Sets,
            Repetitions = we.Repetitions
        }).ToList()
    };
}
