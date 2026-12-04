using System.Globalization;
using System.Text.RegularExpressions;
using FluentValidation;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;

namespace GymManagementApi.Services.Implementations;

public class BookingService : IBookingService
{
    private readonly IBookingRepository _bookingRepository;
    private readonly IUserRepository _userRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly IValidator<CreateBookingDto> _createValidator;

    public BookingService(
        IBookingRepository bookingRepository,
        IUserRepository userRepository,
        ITrainerRepository trainerRepository,
        IValidator<CreateBookingDto> createValidator)
    {
        _bookingRepository = bookingRepository;
        _userRepository = userRepository;
        _trainerRepository = trainerRepository;
        _createValidator = createValidator;
    }

    public async Task<IEnumerable<BookingDto>> GetAllAsync(
        int currentUserId,
        string currentUserRole,
        string? status = null,
        int? trainerId = null,
        string? date = null,
        string? search = null,
        string? scope = null)
    {
        int? filterUserId = null;
        int? filterTrainerId = null;

        if (currentUserRole == nameof(UserRole.User))
        {
            filterUserId = currentUserId;
        }
        else if (currentUserRole == nameof(UserRole.Trainer))
        {
            var linkedTrainer = await ResolveTrainerForUserAsync(currentUserId);
            if (linkedTrainer == null)
            {
                return Array.Empty<BookingDto>();
            }

            filterTrainerId = linkedTrainer.Id;
        }
        else if (trainerId.HasValue && trainerId.Value > 0)
        {
            filterTrainerId = trainerId.Value;
        }

        var bookings = await _bookingRepository.GetAllAsync(filterUserId, filterTrainerId);
        var filtered = ApplyFilters(bookings, status, date, search);

        return filtered
            .OrderByDescending(b => b.SessionDate, StringComparer.Ordinal)
            .ThenBy(b => b.TimeSlot, StringComparer.Ordinal)
            .ThenByDescending(b => b.Id)
            .Select(MapToDto);
    }

    public async Task<List<string>> GetBookedSlotsAsync(int trainerId, string sessionDate)
    {
        if (trainerId <= 0 || string.IsNullOrWhiteSpace(sessionDate))
        {
            return new List<string>();
        }

        return await _bookingRepository.GetBookedSlotsAsync(trainerId, sessionDate.Trim());
    }

    public async Task<ServiceResult<BookingDto>> CreateAsync(CreateBookingDto dto, int currentUserId, string currentUserRole)
    {
        int targetUserId = currentUserId;
        if (currentUserRole == nameof(UserRole.Admin))
        {
            if (!dto.UserId.HasValue || dto.UserId.Value <= 0 || dto.UserId.Value == currentUserId)
            {
                return ServiceResult<BookingDto>.Failure(
                    "Администратор управляет расписанием клуба и не может создавать персональные записи для себя. Для записи используйте аккаунт клиента.",
                    StatusCodes.Status400BadRequest);
            }

            targetUserId = dto.UserId.Value;
        }
        else if (currentUserRole == nameof(UserRole.Trainer))
        {
            var selfTrainer = await _trainerRepository.GetByIdAsync(dto.TrainerId);
            var trainerUser = await _userRepository.GetByIdAsync(currentUserId);
            if (selfTrainer != null && trainerUser != null &&
                ((selfTrainer.UserId.HasValue && selfTrainer.UserId.Value == currentUserId) ||
                 (!string.IsNullOrWhiteSpace(trainerUser.Name) && !string.IsNullOrWhiteSpace(selfTrainer.Name) &&
                  selfTrainer.Name.Trim().Equals(trainerUser.Name.Trim(), StringComparison.OrdinalIgnoreCase))))
            {
                return ServiceResult<BookingDto>.Failure(
                    "Вы являетесь тренером и не можете записаться на тренировку к самому себе.",
                    StatusCodes.Status400BadRequest);
            }

            return ServiceResult<BookingDto>.Failure(
                "Запись на персональные тренировки доступна только клиентам клуба.",
                StatusCodes.Status400BadRequest);
        }

        var validation = await _createValidator.ValidateAsync(dto);
        if (!validation.IsValid)
        {
            return ServiceResult<BookingDto>.Failure(
                validation.Errors[0].ErrorMessage,
                StatusCodes.Status400BadRequest,
                validation.ToDictionary());
        }

        var user = await _userRepository.GetByIdAsync(targetUserId);
        if (user == null)
        {
            return ServiceResult<BookingDto>.Failure("Пользователь не найден.", StatusCodes.Status404NotFound);
        }

        if (user.Role != UserRole.User)
        {
            return ServiceResult<BookingDto>.Failure(
                "Записать на тренировку можно только клиента клуба.",
                StatusCodes.Status400BadRequest);
        }

        var trainer = await _trainerRepository.GetByIdAsync(dto.TrainerId);
        if (trainer == null)
        {
            return ServiceResult<BookingDto>.Failure($"Тренер с ID '{dto.TrainerId}' не найден.", StatusCodes.Status404NotFound);
        }

        var cleanDate = dto.SessionDate.Trim();
        var cleanSlot = dto.TimeSlot.Trim();

        if (await _bookingRepository.HasActiveSlotConflictAsync(dto.TrainerId, cleanDate, cleanSlot))
        {
            return ServiceResult<BookingDto>.Failure(
                "Это время у выбранного тренера уже занято. Выберите другой слот.",
                StatusCodes.Status409Conflict);
        }

        if (await _bookingRepository.HasUserSlotConflictAsync(targetUserId, cleanDate, cleanSlot))
        {
            return ServiceResult<BookingDto>.Failure(
                "У клиента уже есть активная запись на эту дату и время.",
                StatusCodes.Status409Conflict);
        }

        var booking = new SessionBooking
        {
            UserId = targetUserId,
            TrainerId = dto.TrainerId,
            SessionDate = cleanDate,
            TimeSlot = cleanSlot,
            SessionType = string.IsNullOrWhiteSpace(dto.SessionType) ? "1on1" : dto.SessionType.Trim(),
            Status = BookingStatus.Pending,
            Notes = (dto.Notes ?? string.Empty).Trim(),
            CreatedAt = DateTime.UtcNow
        };

        await _bookingRepository.AddAsync(booking);
        await _bookingRepository.SaveChangesAsync();

        var fresh = await _bookingRepository.GetByIdAsync(booking.Id);
        return ServiceResult<BookingDto>.Success(MapToDto(fresh!), StatusCodes.Status201Created);
    }

    public async Task<ServiceResult<BookingDto>> UpdateStatusAsync(
        int id,
        UpdateBookingStatusDto dto,
        int currentUserId,
        string currentUserRole)
    {
        if (!Enum.IsDefined(typeof(BookingStatus), dto.Status))
        {
            return ServiceResult<BookingDto>.Failure("Некорректный статус записи.", StatusCodes.Status400BadRequest);
        }

        var booking = await _bookingRepository.GetByIdTrackingAsync(id);
        if (booking == null)
        {
            return ServiceResult<BookingDto>.Failure($"Запись с ID '{id}' не найдена.", StatusCodes.Status404NotFound);
        }

        if (currentUserRole == nameof(UserRole.User))
        {
            if (booking.UserId != currentUserId)
            {
                return ServiceResult<BookingDto>.Failure("Вы не можете изменять чужую запись.", StatusCodes.Status403Forbidden);
            }

            if (dto.Status != BookingStatus.Cancelled)
            {
                return ServiceResult<BookingDto>.Failure("Клиент может только отменить свою запись.", StatusCodes.Status403Forbidden);
            }
        }
        else if (currentUserRole == nameof(UserRole.Trainer))
        {
            var linkedTrainer = await ResolveTrainerForUserAsync(currentUserId);
            if (linkedTrainer == null || booking.TrainerId != linkedTrainer.Id)
            {
                return ServiceResult<BookingDto>.Failure("Вы можете управлять записями только своих клиентов.", StatusCodes.Status403Forbidden);
            }
        }
        else if (currentUserRole != nameof(UserRole.Admin))
        {
            return ServiceResult<BookingDto>.Failure("Недостаточно прав для изменения статуса записи.", StatusCodes.Status403Forbidden);
        }

        if (booking.Status == BookingStatus.Completed && dto.Status != BookingStatus.Completed && currentUserRole != nameof(UserRole.Admin))
        {
            return ServiceResult<BookingDto>.Failure("Завершённую тренировку нельзя изменить или отменить.", StatusCodes.Status400BadRequest);
        }

        if (currentUserRole == nameof(UserRole.User) && booking.Status == BookingStatus.Cancelled)
        {
            return ServiceResult<BookingDto>.Failure("Запись уже отменена.", StatusCodes.Status400BadRequest);
        }

        if (booking.Status == BookingStatus.Cancelled && dto.Status == BookingStatus.Completed)
        {
            return ServiceResult<BookingDto>.Failure("Нельзя завершить отменённую запись.", StatusCodes.Status400BadRequest);
        }

        if (booking.Status == BookingStatus.Cancelled &&
            (dto.Status == BookingStatus.Pending || dto.Status == BookingStatus.Confirmed))
        {
            var hasConflict = await _bookingRepository.HasActiveSlotConflictAsync(
                booking.TrainerId,
                booking.SessionDate,
                booking.TimeSlot,
                booking.Id);
            if (hasConflict)
            {
                return ServiceResult<BookingDto>.Failure(
                    "Невозможно восстановить запись: выбранное время уже занято.",
                    StatusCodes.Status409Conflict);
            }

            if (await _bookingRepository.HasUserSlotConflictAsync(booking.UserId, booking.SessionDate, booking.TimeSlot, booking.Id))
            {
                return ServiceResult<BookingDto>.Failure(
                    "У клиента уже есть активная запись на эту дату и время.",
                    StatusCodes.Status409Conflict);
            }
        }

        booking.Status = dto.Status;
        if (dto.Status == BookingStatus.Cancelled && !string.IsNullOrWhiteSpace(dto.Reason))
        {
            var cleanReason = dto.Reason.Trim();
            if (cleanReason.Length > 250) cleanReason = cleanReason[..250];
            var reasonPrefix = $"Причина отмены: {cleanReason}";
            booking.Notes = string.IsNullOrWhiteSpace(booking.Notes)
                ? reasonPrefix
                : $"{booking.Notes} | {reasonPrefix}";
        }

        await _bookingRepository.SaveChangesAsync();

        return ServiceResult<BookingDto>.Success(MapToDto(booking));
    }

    public async Task<ServiceResult<BookingDto>> RescheduleAsync(
        int id,
        RescheduleBookingDto dto,
        int currentUserId,
        string currentUserRole)
    {
        var cleanDate = (dto.SessionDate ?? string.Empty).Trim();
        var cleanSlot = (dto.TimeSlot ?? string.Empty).Trim();

        if (!Regex.IsMatch(cleanDate, @"^\d{4}-\d{2}-\d{2}$") ||
            !DateOnly.TryParseExact(cleanDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsedDate) ||
            parsedDate < DateOnly.FromDateTime(DateTime.UtcNow))
        {
            return ServiceResult<BookingDto>.Failure("Укажите корректную дату (сегодня или позже).", StatusCodes.Status400BadRequest);
        }

        if (!Regex.IsMatch(cleanSlot, @"^([01]\d|2[0-3]):[0-5]\d$"))
        {
            return ServiceResult<BookingDto>.Failure("Время должно быть в формате HH:MM.", StatusCodes.Status400BadRequest);
        }

        var booking = await _bookingRepository.GetByIdTrackingAsync(id);
        if (booking == null)
        {
            return ServiceResult<BookingDto>.Failure($"Запись с ID '{id}' не найдена.", StatusCodes.Status404NotFound);
        }

        if (currentUserRole == nameof(UserRole.User))
        {
            if (booking.UserId != currentUserId)
            {
                return ServiceResult<BookingDto>.Failure("Вы не можете переносить чужую запись.", StatusCodes.Status403Forbidden);
            }
        }
        else if (currentUserRole == nameof(UserRole.Trainer))
        {
            var linkedTrainer = await ResolveTrainerForUserAsync(currentUserId);
            if (linkedTrainer == null || booking.TrainerId != linkedTrainer.Id)
            {
                return ServiceResult<BookingDto>.Failure("Вы можете переносить записи только своих клиентов.", StatusCodes.Status403Forbidden);
            }
        }
        else if (currentUserRole != nameof(UserRole.Admin))
        {
            return ServiceResult<BookingDto>.Failure("Недостаточно прав для переноса записи.", StatusCodes.Status403Forbidden);
        }

        if (booking.Status == BookingStatus.Completed || booking.Status == BookingStatus.Cancelled)
        {
            return ServiceResult<BookingDto>.Failure("Перенести можно только активную или ожидающую запись.", StatusCodes.Status400BadRequest);
        }

        if (await _bookingRepository.HasActiveSlotConflictAsync(booking.TrainerId, cleanDate, cleanSlot, booking.Id))
        {
            return ServiceResult<BookingDto>.Failure(
                "Это время у выбранного тренера уже занято. Выберите другой слот.",
                StatusCodes.Status409Conflict);
        }

        if (await _bookingRepository.HasUserSlotConflictAsync(booking.UserId, cleanDate, cleanSlot, booking.Id))
        {
            return ServiceResult<BookingDto>.Failure(
                "У клиента уже есть активная запись на эту дату и время.",
                StatusCodes.Status409Conflict);
        }

        booking.SessionDate = cleanDate;
        booking.TimeSlot = cleanSlot;
        if (dto.Notes != null)
        {
            booking.Notes = dto.Notes.Trim();
        }
        if (currentUserRole == nameof(UserRole.User) && booking.Status == BookingStatus.Confirmed)
        {
            booking.Status = BookingStatus.Pending;
        }

        await _bookingRepository.SaveChangesAsync();

        return ServiceResult<BookingDto>.Success(MapToDto(booking));
    }

    public async Task<ServiceResult> DeleteAsync(int id, int currentUserId, string currentUserRole)
    {
        var booking = await _bookingRepository.GetByIdTrackingAsync(id);
        if (booking == null)
        {
            return ServiceResult.Failure($"Запись с ID '{id}' не найдена.", StatusCodes.Status404NotFound);
        }

        if (currentUserRole != nameof(UserRole.Admin))
        {
            return ServiceResult.Failure("Удалять записи может только администратор.", StatusCodes.Status403Forbidden);
        }

        await _bookingRepository.DeleteAsync(booking);
        await _bookingRepository.SaveChangesAsync();

        return ServiceResult.Ok("Запись удалена.");
    }

    private async Task<Trainer?> ResolveTrainerForUserAsync(int currentUserId)
    {
        var byUserId = await _trainerRepository.GetByUserIdAsync(currentUserId);
        if (byUserId != null) return byUserId;

        var user = await _userRepository.GetByIdAsync(currentUserId);
        if (user == null || string.IsNullOrWhiteSpace(user.Name)) return null;

        return await _trainerRepository.GetByNameAsync(user.Name);
    }

    private static IEnumerable<SessionBooking> ApplyFilters(
        IEnumerable<SessionBooking> items,
        string? status,
        string? date,
        string? search)
    {
        var result = items;

        if (!string.IsNullOrWhiteSpace(status) && !string.Equals(status, "all", StringComparison.OrdinalIgnoreCase))
        {
            var s = status.Trim();
            result = result.Where(b => string.Equals(b.Status.ToString(), s, StringComparison.OrdinalIgnoreCase));
        }

        if (!string.IsNullOrWhiteSpace(date) && !string.Equals(date, "all", StringComparison.OrdinalIgnoreCase))
        {
            var d = date.Trim().ToLowerInvariant();
            var today = DateOnly.FromDateTime(DateTime.UtcNow);
            result = d switch
            {
                "today" => result.Where(b => b.SessionDate == today.ToString("yyyy-MM-dd")),
                "tomorrow" => result.Where(b => b.SessionDate == today.AddDays(1).ToString("yyyy-MM-dd")),
                "week" => result.Where(b =>
                    DateOnly.TryParseExact(b.SessionDate, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var parsed)
                    && parsed >= today && parsed <= today.AddDays(7)),
                _ => result.Where(b => b.SessionDate == date.Trim())
            };
        }

        if (!string.IsNullOrWhiteSpace(search))
        {
            var q = search.Trim().ToLowerInvariant();
            result = result.Where(b =>
                (b.User?.Name?.ToLowerInvariant().Contains(q) ?? false) ||
                (b.User?.Email?.ToLowerInvariant().Contains(q) ?? false) ||
                (b.Trainer?.Name?.ToLowerInvariant().Contains(q) ?? false) ||
                b.Notes.ToLowerInvariant().Contains(q) ||
                b.SessionType.ToLowerInvariant().Contains(q) ||
                b.TimeSlot.ToLowerInvariant().Contains(q));
        }

        return result;
    }

    private static BookingDto MapToDto(SessionBooking b) => new()
    {
        Id = b.Id,
        UserId = b.UserId,
        UserName = b.User?.Name ?? string.Empty,
        UserEmail = b.User?.Email ?? string.Empty,
        TrainerId = b.TrainerId,
        TrainerName = b.Trainer?.Name ?? string.Empty,
        TrainerSpecialization = b.Trainer?.Specialization ?? string.Empty,
        SessionDate = b.SessionDate,
        TimeSlot = b.TimeSlot,
        SessionType = b.SessionType,
        Status = b.Status.ToString(),
        Notes = b.Notes,
        CreatedAt = b.CreatedAt
    };
}
