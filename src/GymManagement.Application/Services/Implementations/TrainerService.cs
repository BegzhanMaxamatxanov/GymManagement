using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

public class TrainerService : ITrainerService
{
    private readonly ITrainerRepository _trainerRepository;
    private readonly IUserRepository _userRepository;
    private readonly IValidator<CreateTrainerDto> _createValidator;
    private readonly IValidator<UpdateTrainerDto> _updateValidator;

    public TrainerService(
        ITrainerRepository trainerRepository,
        IUserRepository userRepository,
        IValidator<CreateTrainerDto> createValidator,
        IValidator<UpdateTrainerDto> updateValidator)
    {
        _trainerRepository = trainerRepository;
        _userRepository = userRepository;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
    }

    public async Task<IEnumerable<TrainerDto>> GetAllAsync()
    {
        var trainers = await _trainerRepository.GetAllAsync();
        return trainers.Select(MapToDto);
    }

    public async Task<ServiceResult<TrainerDto>> GetByIdAsync(int id)
    {
        var trainer = await _trainerRepository.GetByIdAsync(id);
        if (trainer == null)
        {
            return ServiceResult<TrainerDto>.Failure($"Trainer with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        return ServiceResult<TrainerDto>.Success(MapToDto(trainer));
    }

    public async Task<ServiceResult<TrainerDto>> CreateAsync(CreateTrainerDto dto)
    {
        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors[0].ErrorMessage;
            return ServiceResult<TrainerDto>.Failure(firstError, StatusCodes.Status400BadRequest, validation.ToDictionary());
        }

        if (!MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl))
        {
            return ServiceResult<TrainerDto>.Failure("Invalid or unsafe image URL.", StatusCodes.Status400BadRequest);
        }

        var linkCheck = await ValidateLinkedUserAsync(dto.UserId, excludeTrainerId: null);
        if (!linkCheck.IsSuccess)
        {
            return linkCheck;
        }

        var trainer = new Trainer
        {
            Name = dto.Name.Trim(),
            Specialization = dto.Specialization.Trim(),
            ExperienceYears = dto.ExperienceYears,
            ImageUrl = (dto.ImageUrl ?? "").Trim(),
            Bio = (dto.Bio ?? "").Trim(),
            Rating = 4.9,
            SessionsCount = 120,
            ReviewsCount = 45,
            UserId = dto.UserId
        };

        await _trainerRepository.AddAsync(trainer);
        await _trainerRepository.SaveChangesAsync();

        return ServiceResult<TrainerDto>.Success(MapToDto(trainer), StatusCodes.Status201Created);
    }

    public async Task<ServiceResult<TrainerDto>> UpdateAsync(int id, UpdateTrainerDto dto)
    {
        var validation = await _updateValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            var firstError = validation.Errors[0].ErrorMessage;
            return ServiceResult<TrainerDto>.Failure(firstError, StatusCodes.Status400BadRequest, validation.ToDictionary());
        }

        if (!MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl))
        {
            return ServiceResult<TrainerDto>.Failure("Invalid or unsafe image URL.", StatusCodes.Status400BadRequest);
        }

        var trainer = await _trainerRepository.GetByIdTrackingAsync(id);
        if (trainer == null)
        {
            return ServiceResult<TrainerDto>.Failure($"Trainer with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        var linkCheck = await ValidateLinkedUserAsync(dto.UserId, excludeTrainerId: id);
        if (!linkCheck.IsSuccess)
        {
            return linkCheck;
        }

        trainer.Name = dto.Name.Trim();
        trainer.Specialization = dto.Specialization.Trim();
        trainer.ExperienceYears = dto.ExperienceYears;
        trainer.UserId = dto.UserId;
        if (dto.ImageUrl != null)
        {
            trainer.ImageUrl = dto.ImageUrl.Trim();
        }
        if (dto.Bio != null)
        {
            trainer.Bio = dto.Bio.Trim();
        }

        await _trainerRepository.SaveChangesAsync();

        return ServiceResult<TrainerDto>.Success(MapToDto(trainer));
    }

    public async Task<ServiceResult<TrainerDto>> UpdateOwnProfileAsync(int currentUserId, UpdateTrainerProfileDto dto)
    {
        var spec = (dto.Specialization ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(spec) || spec.Length > 100)
        {
            return ServiceResult<TrainerDto>.Failure("Укажите специализацию (до 100 символов).", StatusCodes.Status400BadRequest);
        }

        if (dto.ExperienceYears < 0 || dto.ExperienceYears > 80)
        {
            return ServiceResult<TrainerDto>.Failure("Стаж должен быть от 0 до 80 лет.", StatusCodes.Status400BadRequest);
        }

        if ((dto.Bio ?? string.Empty).Length > 2000)
        {
            return ServiceResult<TrainerDto>.Failure("Описание (био) не должно превышать 2000 символов.", StatusCodes.Status400BadRequest);
        }

        if (!MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl))
        {
            return ServiceResult<TrainerDto>.Failure("Invalid or unsafe image URL.", StatusCodes.Status400BadRequest);
        }

        var linked = await _trainerRepository.GetByUserIdAsync(currentUserId);
        if (linked == null)
        {
            var user = await _userRepository.GetByIdAsync(currentUserId);
            if (user != null && !string.IsNullOrWhiteSpace(user.Name))
            {
                linked = await _trainerRepository.GetByNameAsync(user.Name);
            }
        }

        if (linked == null)
        {
            return ServiceResult<TrainerDto>.Failure("Профиль тренера не привязан к вашему аккаунту.", StatusCodes.Status404NotFound);
        }

        var trainer = await _trainerRepository.GetByIdTrackingAsync(linked.Id);
        if (trainer == null)
        {
            return ServiceResult<TrainerDto>.Failure("Профиль тренера не найден.", StatusCodes.Status404NotFound);
        }

        trainer.Specialization = spec;
        trainer.ExperienceYears = dto.ExperienceYears;
        if (dto.ImageUrl != null)
        {
            trainer.ImageUrl = dto.ImageUrl.Trim();
        }
        if (dto.Bio != null)
        {
            trainer.Bio = dto.Bio.Trim();
        }

        await _trainerRepository.SaveChangesAsync();

        return ServiceResult<TrainerDto>.Success(MapToDto(trainer));
    }

    public async Task<ServiceResult> DeleteAsync(int id)
    {
        var trainer = await _trainerRepository.GetByIdWithPlansAsync(id);
        if (trainer == null)
        {
            return ServiceResult.Failure($"Trainer with ID '{id}' was not found.", StatusCodes.Status404NotFound);
        }

        if (trainer.WorkoutPlans.Any())
        {
            return ServiceResult.Failure("Cannot delete a trainer who has existing workout plans.", StatusCodes.Status400BadRequest);
        }

        if (trainer.SessionBookings.Any(b => b.Status == BookingStatus.Pending || b.Status == BookingStatus.Confirmed))
        {
            return ServiceResult.Failure(
                "Нельзя удалить тренера, у которого есть активные или ожидающие записи клиентов. Сначала отмените или перенесите их.",
                StatusCodes.Status400BadRequest);
        }

        await _trainerRepository.DeleteAsync(trainer);
        await _trainerRepository.SaveChangesAsync();

        return ServiceResult.Ok("Trainer deleted successfully.");
    }

    private async Task<ServiceResult<TrainerDto>> ValidateLinkedUserAsync(int? userId, int? excludeTrainerId)
    {
        if (!userId.HasValue)
        {
            return ServiceResult<TrainerDto>.Success(new TrainerDto());
        }

        var user = await _userRepository.GetByIdAsync(userId.Value);
        if (user == null)
        {
            return ServiceResult<TrainerDto>.Failure($"Пользователь с ID '{userId.Value}' не найден.", StatusCodes.Status404NotFound);
        }

        if (user.Role != UserRole.Trainer)
        {
            return ServiceResult<TrainerDto>.Failure("К карточке тренера можно привязать только пользователя с ролью Trainer.", StatusCodes.Status400BadRequest);
        }

        var existing = await _trainerRepository.GetByUserIdAsync(userId.Value);
        if (existing != null && (!excludeTrainerId.HasValue || existing.Id != excludeTrainerId.Value))
        {
            return ServiceResult<TrainerDto>.Failure("Этот аккаунт тренера уже привязан к другой карточке.", StatusCodes.Status409Conflict);
        }

        return ServiceResult<TrainerDto>.Success(new TrainerDto());
    }

    private static TrainerDto MapToDto(Trainer t) => new()
    {
        Id = t.Id,
        Name = t.Name,
        Specialization = t.Specialization,
        ExperienceYears = t.ExperienceYears,
        ImageUrl = t.ImageUrl,
        Bio = t.Bio,
        Rating = t.Rating,
        SessionsCount = t.SessionsCount,
        ReviewsCount = t.ReviewsCount,
        UserId = t.UserId
    };
}
