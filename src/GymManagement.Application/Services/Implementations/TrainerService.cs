using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

public class TrainerService : ITrainerService
{
    private const string BadImage = "Некорректная или небезопасная ссылка на изображение.";

    private readonly ITrainerRepository _trainers;
    private readonly IBookingRepository _bookings;
    private readonly IUserRepository _users;
    private readonly ISpecializationService _specializations;
    private readonly IMediaCleanup _media;
    private readonly IAuditService _audit;
    private readonly IClubClock _clock;
    private readonly IValidator<CreateTrainerDto> _createValidator;
    private readonly IValidator<UpdateTrainerDto> _updateValidator;
    private readonly IValidator<UpdateTrainerProfileDto> _profileValidator;

    public TrainerService(ITrainerRepository trainers, IBookingRepository bookings, IUserRepository users,
        ISpecializationService specializations, IMediaCleanup media, IAuditService audit, IClubClock clock, IValidator<CreateTrainerDto> createValidator,
        IValidator<UpdateTrainerDto> updateValidator, IValidator<UpdateTrainerProfileDto> profileValidator)
    {
        _trainers = trainers;
        _bookings = bookings;
        _users = users;
        _specializations = specializations;
        _media = media;
        _audit = audit;
        _clock = clock;
        _createValidator = createValidator;
        _updateValidator = updateValidator;
        _profileValidator = profileValidator;
    }

    public async Task<IEnumerable<TrainerDto>> GetAllAsync(CurrentUser? caller, bool includeArchived)
    {
        var trainers = await _trainers.GetAllAsync(includeArchived && caller is { IsAdmin: true });
        var completed = await _bookings.GetCompletedCountsByTrainerAsync();
        return trainers.Select(t => ToDto(t, completed.GetValueOrDefault(t.Id), caller));
    }

    public async Task<ServiceResult<TrainerDto>> GetByIdAsync(int id, CurrentUser? caller)
    {
        var trainer = await _trainers.GetByIdAsync(id);
        return trainer == null || (trainer.IsArchived && caller is not { IsAdmin: true })
            ? Missing()
            : ServiceResult<TrainerDto>.Success(await DetailsAsync(trainer, caller));
    }

    public async Task<ServiceResult<TrainerDto>> CreateAsync(CreateTrainerDto dto, CurrentUser caller)
    {
        if (await _createValidator.CheckAsync<CreateTrainerDto, TrainerDto>(dto) is { } invalid) return invalid;
        if (!MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl)) return ServiceResult<TrainerDto>.Failure(BadImage);
        if (await CheckLinkAsync(dto.UserId, null) is { } problem) return problem;
        if (await _specializations.ResolveAsync(dto.Specialization) is not { } specialization) return UnknownSpecialization();

        var trainer = new Trainer
        {
            Name = dto.Name.Trim(),
            Specialization = specialization,
            ExperienceYears = dto.ExperienceYears,
            ImageUrl = (dto.ImageUrl ?? string.Empty).Trim(),
            Bio = (dto.Bio ?? string.Empty).Trim(),
            UserId = dto.UserId
        };
        await _trainers.AddAsync(trainer);
        await _trainers.SaveChangesAsync();
        await _audit.StageAsync(caller.Id, "trainer.created", "Trainer", trainer.Id, trainer.Name);
        await _trainers.SaveChangesAsync();
        return ServiceResult<TrainerDto>.Success(ToDto(trainer, 0, caller), StatusCodes.Status201Created);
    }

    public async Task<ServiceResult<TrainerDto>> UpdateAsync(int id, UpdateTrainerDto dto, CurrentUser caller)
    {
        if (await _updateValidator.CheckAsync<UpdateTrainerDto, TrainerDto>(dto) is { } invalid) return invalid;
        var trainer = await _trainers.GetByIdTrackingAsync(id);
        if (trainer == null) return Missing();
        if (!MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl, trainer.ImageUrl)) return ServiceResult<TrainerDto>.Failure(BadImage);
        if (await CheckLinkAsync(dto.UserId, id) is { } problem) return problem;
        if (await ResolveForCardAsync(dto.Specialization, trainer) is not { } specialization) return UnknownSpecialization();

        var previousImage = trainer.ImageUrl;
        trainer.Name = dto.Name.Trim();
        trainer.Specialization = specialization;
        trainer.ExperienceYears = dto.ExperienceYears;
        trainer.UserId = dto.UserId;
        if (dto.ImageUrl != null) trainer.ImageUrl = dto.ImageUrl.Trim();
        if (dto.Bio != null) trainer.Bio = dto.Bio.Trim();
        await _audit.StageAsync(caller.Id, "trainer.updated", "Trainer", trainer.Id, trainer.Name);
        await _trainers.SaveChangesAsync();
        await _media.ReleaseAsync(previousImage, trainer.ImageUrl);
        return ServiceResult<TrainerDto>.Success(await DetailsAsync(trainer, caller));
    }

    public async Task<ServiceResult<TrainerDto>> UpdateOwnProfileAsync(CurrentUser caller, UpdateTrainerProfileDto dto)
    {
        if (await _profileValidator.CheckAsync<UpdateTrainerProfileDto, TrainerDto>(dto) is { } invalid) return invalid;
        var trainer = await _trainers.GetByUserIdTrackingAsync(caller.Id);
        if (trainer == null || trainer.IsArchived) return NoCard<TrainerDto>();
        if (!MediaUrlValidator.IsSafeImageUrl(dto.ImageUrl, trainer.ImageUrl)) return ServiceResult<TrainerDto>.Failure(BadImage);

        if (await ResolveForCardAsync(dto.Specialization, trainer) is not { } specialization) return UnknownSpecialization();

        var previousImage = trainer.ImageUrl;
        trainer.Specialization = specialization;
        trainer.ExperienceYears = dto.ExperienceYears;
        if (dto.ImageUrl != null) trainer.ImageUrl = dto.ImageUrl.Trim();
        if (dto.Bio != null) trainer.Bio = dto.Bio.Trim();
        await _trainers.SaveChangesAsync();
        await _media.ReleaseAsync(previousImage, trainer.ImageUrl);
        return ServiceResult<TrainerDto>.Success(await DetailsAsync(trainer, caller));
    }

    public async Task<ServiceResult> ArchiveAsync(int id, CurrentUser caller)
    {
        var trainer = await _trainers.GetByIdTrackingAsync(id);
        if (trainer == null) return ServiceResult.Failure("Тренер не найден.", StatusCodes.Status404NotFound);

        var now = _clock.LocalNow;
        var upcoming = await _bookings.GetUpcomingActiveAsync(null, id, DateOnly.FromDateTime(now), TimeOnly.FromDateTime(now));
        if (upcoming.Count > 0)
        {
            return ServiceResult.Failure(
                $"У тренера есть предстоящие записи ({upcoming.Count}). Сначала отмените или перенесите их.",
                StatusCodes.Status409Conflict);
        }

        trainer.IsArchived = true;
        await _audit.StageAsync(caller.Id, "trainer.archived", "Trainer", trainer.Id, trainer.Name);
        await _trainers.SaveChangesAsync();
        return ServiceResult.Ok("Тренер переведён в архив. История тренировок сохранена.");
    }

    public async Task<ServiceResult<TrainerDto>> RestoreAsync(int id, CurrentUser caller)
    {
        var trainer = await _trainers.GetByIdTrackingAsync(id);
        if (trainer == null) return Missing();
        trainer.IsArchived = false;
        await _audit.StageAsync(caller.Id, "trainer.restored", "Trainer", trainer.Id, trainer.Name);
        await _trainers.SaveChangesAsync();
        return ServiceResult<TrainerDto>.Success(await DetailsAsync(trainer, caller));
    }

    public async Task<ServiceResult<List<ClientDto>>> GetOwnClientsAsync(CurrentUser caller)
    {
        var card = await _trainers.GetByUserIdAsync(caller.Id);
        if (card == null || card.IsArchived) return NoCard<List<ClientDto>>();
        var clients = await _bookings.GetClientsOfTrainerAsync(card.Id);
        return ServiceResult<List<ClientDto>>.Success(
            clients.Select(c => new ClientDto(c.Id, c.Name, c.Email, c.PhoneNumber)).ToList());
    }

    /// <summary>A card may keep a value that has since been removed from the list.</summary>
    private async Task<string?> ResolveForCardAsync(string requested, Trainer card) =>
        string.Equals(requested.Trim(), card.Specialization, StringComparison.OrdinalIgnoreCase)
            ? card.Specialization
            : await _specializations.ResolveAsync(requested);

    private static ServiceResult<TrainerDto> UnknownSpecialization() =>
        ServiceResult<TrainerDto>.Failure("Выберите специализацию из списка.");

    private async Task<ServiceResult<TrainerDto>?> CheckLinkAsync(int? userId, int? trainerId)
    {
        if (userId is not { } id) return null;
        var user = await _users.GetByIdAsync(id);
        if (user == null || user.DeletedAt != null) return ServiceResult<TrainerDto>.NotFound("Пользователь не найден.");
        if (user.Role != UserRole.Trainer) return ServiceResult<TrainerDto>.Failure("К карточке можно привязать только аккаунт тренера.");
        var existing = await _trainers.GetByUserIdAsync(id);
        return existing != null && existing.Id != trainerId
            ? ServiceResult<TrainerDto>.Conflict("Этот аккаунт уже привязан к другой карточке тренера.")
            : null;
    }

    private async Task<TrainerDto> DetailsAsync(Trainer trainer, CurrentUser? caller) =>
        ToDto(trainer, await _bookings.CountCompletedByTrainerAsync(trainer.Id), caller);

    private static ServiceResult<TrainerDto> Missing() => ServiceResult<TrainerDto>.NotFound("Тренер не найден.");

    private static ServiceResult<T> NoCard<T>() => ServiceResult<T>.NotFound("Профиль тренера не привязан к вашему аккаунту.");

    private static TrainerDto ToDto(Trainer t, int completed, CurrentUser? caller) => new()
    {
        Id = t.Id,
        Name = t.Name,
        Specialization = t.Specialization,
        ExperienceYears = t.ExperienceYears,
        ImageUrl = t.ImageUrl,
        Bio = t.Bio,
        CompletedSessions = completed,
        IsArchived = t.IsArchived,
        UserId = caller != null && (caller.IsAdmin || caller.Id == t.UserId) ? t.UserId : null
    };
}
