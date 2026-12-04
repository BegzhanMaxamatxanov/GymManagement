using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

/// <inheritdoc />
public class WorkoutPlanService : IWorkoutPlanService
{
    private const string NotYours = "Вы можете управлять только своими программами тренировок.";

    private readonly IWorkoutPlanRepository _plans;
    private readonly ITrainerRepository _trainers;
    private readonly IExerciseRepository _exercises;
    private readonly IUserRepository _users;
    private readonly IBookingRepository _bookings;
    private readonly INotificationService _notifications;
    private readonly IClubClock _clock;
    private readonly IValidator<CreateWorkoutPlanDto> _createValidator;
    private readonly IValidator<UpdateWorkoutPlanDto> _updateValidator;

    public WorkoutPlanService(IWorkoutPlanRepository plans, ITrainerRepository trainers, IExerciseRepository exercises,
        IUserRepository users, IBookingRepository bookings, INotificationService notifications, IClubClock clock,
        IValidator<CreateWorkoutPlanDto> createValidator, IValidator<UpdateWorkoutPlanDto> updateValidator)
    {
        _plans = plans;
        _trainers = trainers;
        _exercises = exercises;
        _users = users;
        _bookings = bookings;
        _notifications = notifications;
        _clock = clock;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<List<WorkoutPlanDto>> GetAllAsync(CurrentUser caller)
    {
        List<WorkoutPlan> plans;
        if (caller.IsAdmin) plans = await _plans.GetAllAsync();
        else if (caller.IsClient) plans = await _plans.GetAllAsync(assignedUserId: caller.Id);
        else
        {
            var card = await _trainers.GetByUserIdAsync(caller.Id);
            plans = card == null ? new List<WorkoutPlan>() : await _plans.GetAllAsync(trainerId: card.Id);
        }
        return plans.Select(ToDto).ToList();
    }

    public async Task<ServiceResult<WorkoutPlanDto>> GetByIdAsync(int id, CurrentUser caller)
    {
        var plan = await _plans.GetByIdAsync(id);
        if (plan == null) return Missing();
        var allowed = caller.IsClient
            ? await _plans.GetAssignmentAsync(id, caller.Id) != null
            : await CanManageAsync(plan, caller);
        return allowed ? ServiceResult<WorkoutPlanDto>.Success(ToDto(plan)) : Missing();
    }

    public async Task<ServiceResult<WorkoutPlanDto>> CreateAsync(CreateWorkoutPlanDto dto, CurrentUser caller)
    {
        if (caller.IsTrainer)
        {
            var own = await _trainers.GetByUserIdAsync(caller.Id);
            if (own == null || own.IsArchived) return ServiceResult<WorkoutPlanDto>.Forbidden("Профиль тренера не привязан к вашему аккаунту.");
            if (dto.TrainerId <= 0) dto.TrainerId = own.Id;
            if (dto.TrainerId != own.Id) return ServiceResult<WorkoutPlanDto>.Forbidden("Тренер создаёт программы только от своего имени.");
        }
        if (await _createValidator.CheckAsync<CreateWorkoutPlanDto, WorkoutPlanDto>(dto) is { } invalid) return invalid;

        var trainer = await _trainers.GetByIdAsync(dto.TrainerId);
        if (trainer == null || trainer.IsArchived) return ServiceResult<WorkoutPlanDto>.NotFound("Тренер не найден.");
        if (await CheckExercisesAsync(dto.Exercises) is { } problem) return problem;

        var plan = new WorkoutPlan
        {
            Name = dto.Name.Trim(),
            Description = dto.Description.Trim(),
            TrainerId = dto.TrainerId,
            CreatedAt = _clock.UtcNow,
            WorkoutExercises = dto.Exercises
                .Select(e => new WorkoutExercise { ExerciseId = e.ExerciseId, Sets = e.Sets, Repetitions = e.Repetitions })
                .ToList()
        };
        await _plans.AddAsync(plan);
        await _plans.SaveChangesAsync();
        return ServiceResult<WorkoutPlanDto>.Success(ToDto((await _plans.GetByIdAsync(plan.Id))!), StatusCodes.Status201Created);
    }

    public async Task<ServiceResult<WorkoutPlanDto>> UpdateAsync(int id, UpdateWorkoutPlanDto dto, CurrentUser caller)
    {
        if (await _updateValidator.CheckAsync<UpdateWorkoutPlanDto, WorkoutPlanDto>(dto) is { } invalid) return invalid;
        var plan = await _plans.GetByIdForUpdateAsync(id);
        if (plan == null) return Missing();
        if (!await CanManageAsync(plan, caller)) return ServiceResult<WorkoutPlanDto>.Forbidden(NotYours);
        if (await CheckExercisesAsync(dto.Exercises) is { } problem) return problem;

        plan.Name = dto.Name.Trim();
        plan.Description = dto.Description.Trim();

        var desired = dto.Exercises.ToDictionary(e => e.ExerciseId);
        plan.WorkoutExercises.RemoveAll(we => !desired.ContainsKey(we.ExerciseId));
        foreach (var existing in plan.WorkoutExercises)
        {
            existing.Sets = desired[existing.ExerciseId].Sets;
            existing.Repetitions = desired[existing.ExerciseId].Repetitions;
        }
        var kept = plan.WorkoutExercises.Select(we => we.ExerciseId).ToHashSet();
        plan.WorkoutExercises.AddRange(dto.Exercises
            .Where(e => !kept.Contains(e.ExerciseId))
            .Select(e => new WorkoutExercise { WorkoutPlanId = plan.Id, ExerciseId = e.ExerciseId, Sets = e.Sets, Repetitions = e.Repetitions }));

        await _plans.SaveChangesAsync();
        return ServiceResult<WorkoutPlanDto>.Success(ToDto((await _plans.GetByIdAsync(plan.Id))!));
    }

    public async Task<ServiceResult> DeleteAsync(int id, CurrentUser caller)
    {
        var plan = await _plans.GetByIdForUpdateAsync(id);
        if (plan == null) return ServiceResult.Failure("Программа не найдена.", StatusCodes.Status404NotFound);
        if (!await CanManageAsync(plan, caller)) return ServiceResult.Failure(NotYours, StatusCodes.Status403Forbidden);
        await _plans.DeleteAsync(plan);
        await _plans.SaveChangesAsync();
        return ServiceResult.Ok("Программа удалена.");
    }

    public async Task<ServiceResult<List<PlanAssigneeDto>>> GetAssigneesAsync(int planId, CurrentUser caller)
    {
        var plan = await _plans.GetByIdAsync(planId);
        if (plan == null) return ServiceResult<List<PlanAssigneeDto>>.NotFound("Программа не найдена.");
        if (!await CanManageAsync(plan, caller)) return ServiceResult<List<PlanAssigneeDto>>.Forbidden(NotYours);
        var assignments = await _plans.GetAssignmentsAsync(planId);
        return ServiceResult<List<PlanAssigneeDto>>.Success(assignments
            .Select(a => new PlanAssigneeDto(a.UserId, a.User?.Name ?? string.Empty, a.User?.Email ?? string.Empty, UtcDates.Normalize(a.AssignedAt)))
            .ToList());
    }

    public async Task<ServiceResult> AssignAsync(int planId, int userId, CurrentUser caller)
    {
        var plan = await _plans.GetByIdAsync(planId);
        if (plan == null) return ServiceResult.Failure("Программа не найдена.", StatusCodes.Status404NotFound);
        if (!await CanManageAsync(plan, caller)) return ServiceResult.Failure(NotYours, StatusCodes.Status403Forbidden);

        var client = await _users.GetByIdAsync(userId);
        if (client is not { Role: UserRole.User, DeletedAt: null })
        {
            return ServiceResult.Failure("Клиент не найден.", StatusCodes.Status404NotFound);
        }
        if (caller.IsTrainer && !await _bookings.IsClientOfTrainerAsync(plan.TrainerId, userId))
        {
            return ServiceResult.Failure("Назначать программы можно только своим клиентам (тем, кто к вам записывался).", StatusCodes.Status403Forbidden);
        }
        if (await _plans.GetAssignmentAsync(planId, userId) != null)
        {
            return ServiceResult.Failure("Программа уже назначена этому клиенту.", StatusCodes.Status409Conflict);
        }

        await _plans.AddAssignmentAsync(new WorkoutPlanAssignment
        {
            WorkoutPlanId = planId,
            UserId = userId,
            AssignedByUserId = caller.Id,
            AssignedAt = _clock.UtcNow
        });
        var text = $"Вам назначена программа «{plan.Name}».";
        await _notifications.StageAsync(userId, "Новая программа тренировок", text);
        await _plans.SaveChangesAsync();
        await _notifications.SendEmailAsync(client, "новая программа тренировок", text);
        return ServiceResult.Ok("Программа назначена.");
    }

    public async Task<ServiceResult> UnassignAsync(int planId, int userId, CurrentUser caller)
    {
        var plan = await _plans.GetByIdAsync(planId);
        if (plan == null) return ServiceResult.Failure("Программа не найдена.", StatusCodes.Status404NotFound);
        if (!await CanManageAsync(plan, caller)) return ServiceResult.Failure(NotYours, StatusCodes.Status403Forbidden);
        var assignment = await _plans.GetAssignmentAsync(planId, userId);
        if (assignment == null) return ServiceResult.Failure("Назначение не найдено.", StatusCodes.Status404NotFound);
        _plans.RemoveAssignment(assignment);
        await _plans.SaveChangesAsync();
        return ServiceResult.Ok("Назначение снято.");
    }

    private async Task<bool> CanManageAsync(WorkoutPlan plan, CurrentUser caller) =>
        caller.IsAdmin || (caller.IsTrainer && (await _trainers.GetByUserIdAsync(caller.Id))?.Id == plan.TrainerId);

    private async Task<ServiceResult<WorkoutPlanDto>?> CheckExercisesAsync(List<WorkoutExerciseInputDto> inputs)
    {
        var ids = inputs.Select(e => e.ExerciseId).Distinct().ToList();
        if (ids.Count != inputs.Count) return ServiceResult<WorkoutPlanDto>.Failure("Нельзя добавить одно упражнение дважды.");
        return await _exercises.CountByIdsAsync(ids) == ids.Count
            ? null
            : ServiceResult<WorkoutPlanDto>.NotFound("Некоторые упражнения не найдены.");
    }

    private static ServiceResult<WorkoutPlanDto> Missing() => ServiceResult<WorkoutPlanDto>.NotFound("Программа не найдена.");

    private static WorkoutPlanDto ToDto(WorkoutPlan wp) => new()
    {
        Id = wp.Id,
        Name = wp.Name,
        Description = wp.Description,
        TrainerId = wp.TrainerId,
        TrainerName = wp.Trainer?.Name ?? string.Empty,
        CreatedAt = UtcDates.Normalize(wp.CreatedAt),
        Exercises = wp.WorkoutExercises.Select(we => new WorkoutExerciseItemDto
        {
            ExerciseId = we.ExerciseId,
            ExerciseName = we.Exercise?.Name ?? string.Empty,
            Sets = we.Sets,
            Repetitions = we.Repetitions
        }).ToList()
    };
}
