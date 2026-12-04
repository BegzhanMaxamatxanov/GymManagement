using System.Globalization;
using FluentValidation;
using GymManagementApi.Common;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Options;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace GymManagementApi.Services.Implementations;

public class BookingService : IBookingService
{
    private const string DateFormat = "yyyy-MM-dd";
    private const string TimeFormat = "HH:mm";
    private const string SlotTaken = "Это время у выбранного тренера уже занято. Выберите другой слот.";
    private const string ClientBusy = "У клиента уже есть активная запись на эту дату и время.";

    private readonly IBookingRepository _bookings;
    private readonly IUserRepository _users;
    private readonly ITrainerRepository _trainers;
    private readonly IMembershipRepository _memberships;
    private readonly INotificationService _notifications;
    private readonly IAuditService _audit;
    private readonly IClubClock _clock;
    private readonly ClubOptions _club;
    private readonly IValidator<CreateBookingDto> _createValidator;
    private readonly IValidator<RescheduleBookingDto> _rescheduleValidator;

    public BookingService(
        IBookingRepository bookings, IUserRepository users, ITrainerRepository trainers,
        IMembershipRepository memberships, INotificationService notifications, IAuditService audit,
        IClubClock clock, IOptions<ClubOptions> club, IValidator<CreateBookingDto> createValidator,
        IValidator<RescheduleBookingDto> rescheduleValidator)
    {
        _bookings = bookings;
        _users = users;
        _trainers = trainers;
        _memberships = memberships;
        _notifications = notifications;
        _audit = audit;
        _clock = clock;
        _club = club.Value;
        _createValidator = createValidator;
        _rescheduleValidator = rescheduleValidator;
    }

    public async Task<PagedList<BookingDto>> GetPageAsync(CurrentUser caller, BookingQuery query, PagedQuery page)
    {
        await CancelStaleAsync();

        int? userId = caller.IsClient ? caller.Id : null;
        int? trainerId = caller.IsAdmin && query.TrainerId > 0 ? query.TrainerId : null;
        if (caller.IsTrainer)
        {
            var card = await _trainers.GetByUserIdAsync(caller.Id);
            if (card == null) return new PagedList<BookingDto>(Array.Empty<BookingDto>(), 0);
            trainerId = card.Id;
        }

        BookingStatus? status = Enum.TryParse<BookingStatus>(query.Status, true, out var parsed) && Enum.IsDefined(parsed)
            ? parsed
            : null;
        var today = _clock.Today;
        DateOnly? from = null, to = null;
        switch (query.Date?.Trim().ToLowerInvariant())
        {
            case "today": from = to = today; break;
            case "tomorrow": from = to = today.AddDays(1); break;
            case "week": from = today; to = today.AddDays(7); break;
            default:
                if (TryDate(query.Date, out var day)) from = to = day;
                break;
        }

        var result = await _bookings.GetPageAsync(new BookingFilter(userId, trainerId, status, from, to, query.Search), page);
        return result.Map(ToDto);
    }

    public async Task<List<string>> GetBookedSlotsAsync(int trainerId, string sessionDate)
    {
        if (trainerId <= 0 || !TryDate(sessionDate, out var date)) return new List<string>();
        await CancelStaleAsync();
        return (await _bookings.GetBookedSlotsAsync(trainerId, date))
            .OrderBy(t => t)
            .Select(t => t.ToString(TimeFormat, CultureInfo.InvariantCulture))
            .ToList();
    }

    public async Task<ServiceResult<BookingDto>> CreateAsync(CreateBookingDto dto, CurrentUser caller)
    {
        if (caller.IsTrainer) return ServiceResult<BookingDto>.Failure("Запись на тренировки доступна только клиентам клуба.");
        if (caller.IsAdmin && (dto.UserId is not > 0 || dto.UserId == caller.Id))
        {
            return ServiceResult<BookingDto>.Failure("Выберите клиента, которого нужно записать.");
        }
        if (await _createValidator.CheckAsync<CreateBookingDto, BookingDto>(dto) is { } invalid) return invalid;

        var clientId = caller.IsAdmin ? dto.UserId!.Value : caller.Id;
        var schedule = ParseSchedule(dto.SessionDate, dto.TimeSlot);
        if (!schedule.IsSuccess) return schedule.As<BookingDto>();
        var (date, time) = schedule.Data;

        await CancelStaleAsync();
        var mails = new List<(User? To, string Title, string Text)>();

        var result = await _users.ExecuteInTransactionAsync(async () =>
        {
            var client = await _users.GetByIdForUpdateAsync(clientId);
            if (client == null || client.DeletedAt != null) return ServiceResult<BookingDto>.NotFound("Клиент не найден.");
            if (client.Role != UserRole.User) return ServiceResult<BookingDto>.Failure("Записать на тренировку можно только клиента клуба.");
            if (client.IsBlocked) return ServiceResult<BookingDto>.Forbidden("Аккаунт клиента заблокирован.");

            var trainer = await _trainers.GetByIdAsync(dto.TrainerId);
            if (trainer == null || trainer.IsArchived) return ServiceResult<BookingDto>.NotFound("Тренер не найден.");

            if (await CheckSlotAsync(client.Id, trainer.Id, date, time, null) is { } problem) return problem;

            var booking = new SessionBooking
            {
                UserId = client.Id,
                TrainerId = trainer.Id,
                SessionDate = date,
                TimeSlot = time,
                SessionType = string.IsNullOrWhiteSpace(dto.SessionType) ? "1on1" : dto.SessionType.Trim(),
                Status = BookingStatus.Pending,
                Notes = (dto.Notes ?? string.Empty).Trim(),
                CreatedAt = _clock.UtcNow
            };
            await _bookings.AddAsync(booking);

            var when = BookingMessages.When(booking);
            await NotifyAsync(mails, trainer.UserId, "новая запись", $"{client.Name} записался(-ась) на {when}. Подтвердите запись.");
            if (caller.IsAdmin) await NotifyAsync(mails, client.Id, "вас записали на тренировку", $"{trainer.Name}, {when}.");
            await _bookings.SaveChangesAsync();

            var fresh = await _bookings.GetByIdAsync(booking.Id);
            return ServiceResult<BookingDto>.Success(ToDto(fresh!), StatusCodes.Status201Created);
        }, r => r.IsSuccess);

        if (result.IsSuccess) await SendAsync(mails);
        return result;
    }

    public async Task<ServiceResult<BookingDto>> UpdateStatusAsync(int id, UpdateBookingStatusDto dto, CurrentUser caller)
    {
        if (!Enum.IsDefined(dto.Status)) return ServiceResult<BookingDto>.Failure("Некорректный статус записи.");

        return await WithBookingAsync(id, caller, async (booking, mails) =>
        {
            var target = dto.Status;
            if (booking.Status == target) return ServiceResult<BookingDto>.Success(ToDto(booking));
            if (caller.IsClient && target != BookingStatus.Cancelled)
            {
                return ServiceResult<BookingDto>.Forbidden("Клиент может только отменить свою запись.");
            }

            var started = HasStarted(booking);
            switch (booking.Status, target)
            {
                case (BookingStatus.Pending, BookingStatus.Confirmed):
                    if (started) return ServiceResult<BookingDto>.Failure("Время этой тренировки уже прошло.");
                    break;
                case (BookingStatus.Pending or BookingStatus.Confirmed, BookingStatus.Cancelled):
                    if (caller.IsClient && !CanClientChange(booking)) return TooLate();
                    break;
                case (BookingStatus.Confirmed, BookingStatus.Completed or BookingStatus.NoShow):
                    if (!started) return ServiceResult<BookingDto>.Failure("Отметить результат можно только после начала тренировки.");
                    break;
                case (BookingStatus.Completed, BookingStatus.NoShow) or (BookingStatus.NoShow, BookingStatus.Completed):
                    if (!caller.IsAdmin) return ServiceResult<BookingDto>.Forbidden("Исправить результат может только администратор.");
                    break;
                case (BookingStatus.Cancelled, BookingStatus.Pending or BookingStatus.Confirmed):
                    if (!caller.IsAdmin) return ServiceResult<BookingDto>.Forbidden("Восстановить запись может только администратор.");
                    if (await CheckSlotAsync(booking.UserId, booking.TrainerId, booking.SessionDate, booking.TimeSlot, booking.Id) is { } problem)
                    {
                        return problem;
                    }
                    break;
                default:
                    return ServiceResult<BookingDto>.Failure($"Нельзя изменить статус «{booking.Status}» на «{target}».");
            }

            booking.Status = target;
            if (target == BookingStatus.Cancelled && !string.IsNullOrWhiteSpace(dto.Reason))
            {
                var reason = dto.Reason.Trim();
                BookingMessages.AppendNote(booking, $"Причина отмены: {(reason.Length > 250 ? reason[..250] : reason)}");
            }

            var when = BookingMessages.When(booking);
            if (target is BookingStatus.Confirmed or BookingStatus.Cancelled)
            {
                var verb = target == BookingStatus.Confirmed ? "подтверждена" : "отменена";
                await NotifyCounterpartAsync(mails, caller, booking, $"тренировка {verb}",
                    $"Тренировка {when} ({booking.Trainer?.Name}, клиент {booking.User?.Name}) {verb}.");
            }
            if (caller.IsAdmin)
            {
                await _audit.StageAsync(caller.Id, "booking.status", "SessionBooking", booking.Id, target.ToString());
            }

            await _bookings.SaveChangesAsync();
            return ServiceResult<BookingDto>.Success(ToDto(booking));
        });
    }

    public async Task<ServiceResult<BookingDto>> RescheduleAsync(int id, RescheduleBookingDto dto, CurrentUser caller)
    {
        if (await _rescheduleValidator.CheckAsync<RescheduleBookingDto, BookingDto>(dto) is { } invalid) return invalid;
        var schedule = ParseSchedule(dto.SessionDate, dto.TimeSlot);
        if (!schedule.IsSuccess) return schedule.As<BookingDto>();
        var (date, time) = schedule.Data;

        return await WithBookingAsync(id, caller, async (booking, mails) =>
        {
            if (booking.Status is not (BookingStatus.Pending or BookingStatus.Confirmed))
            {
                return ServiceResult<BookingDto>.Failure("Перенести можно только активную или ожидающую запись.");
            }
            if (caller.IsClient && !CanClientChange(booking)) return TooLate();
            if (await CheckSlotAsync(booking.UserId, booking.TrainerId, date, time, booking.Id) is { } problem) return problem;

            var before = BookingMessages.When(booking);
            booking.SessionDate = date;
            booking.TimeSlot = time;
            if (dto.Notes != null) booking.Notes = dto.Notes.Trim();
            if (caller.IsClient) booking.Status = BookingStatus.Pending;

            await NotifyCounterpartAsync(mails, caller, booking, "тренировка перенесена",
                $"Тренировка перенесена с {before} на {BookingMessages.When(booking)}.");
            await _bookings.SaveChangesAsync();
            return ServiceResult<BookingDto>.Success(ToDto(booking));
        });
    }

    public async Task<ServiceResult> DeleteAsync(int id, CurrentUser caller)
    {
        if (!caller.IsAdmin) return ServiceResult.Failure("Удалять записи может только администратор.", StatusCodes.Status403Forbidden);
        var booking = await _bookings.GetByIdTrackingAsync(id);
        if (booking == null) return ServiceResult.Failure("Запись не найдена.", StatusCodes.Status404NotFound);

        await _audit.StageAsync(caller.Id, "booking.deleted", "SessionBooking", booking.Id,
            $"client {booking.UserId}, trainer {booking.TrainerId}, {BookingMessages.When(booking)}, {booking.Status}");
        await _bookings.DeleteAsync(booking);
        await _bookings.SaveChangesAsync();
        return ServiceResult.Ok("Запись удалена.");
    }

    /// <summary>Locks the client's row so that concurrent changes of one client's schedule are serialized.</summary>
    private async Task<ServiceResult<BookingDto>> WithBookingAsync(
        int id, CurrentUser caller, Func<SessionBooking, List<(User? To, string Title, string Text)>, Task<ServiceResult<BookingDto>>> action)
    {
        await CancelStaleAsync();
        var probe = await _bookings.GetByIdAsync(id);
        if (probe == null) return Missing();
        if (caller.IsClient && probe.UserId != caller.Id) return Missing();
        if (caller.IsTrainer)
        {
            var card = await _trainers.GetByUserIdAsync(caller.Id);
            if (card == null || card.Id != probe.TrainerId)
            {
                return ServiceResult<BookingDto>.Forbidden("Вы можете управлять записями только своих клиентов.");
            }
        }

        var mails = new List<(User? To, string Title, string Text)>();
        var result = await _users.ExecuteInTransactionAsync(async () =>
        {
            await _users.GetByIdForUpdateAsync(probe.UserId);
            var booking = await _bookings.GetByIdTrackingAsync(id);
            return booking == null ? Missing() : await action(booking, mails);
        }, r => r.IsSuccess);

        if (result.IsSuccess) await SendAsync(mails);
        return result;
    }

    private async Task<ServiceResult<BookingDto>?> CheckSlotAsync(int clientId, int trainerId, DateOnly date, TimeOnly time, int? excludeId)
    {
        var startUtc = _clock.ToUtc(date, time);
        if (startUtc <= _clock.UtcNow) return ServiceResult<BookingDto>.Failure("Нельзя записаться на прошедшее время.");
        if (date > _clock.Today.AddDays(_club.BookingHorizonDays))
        {
            return ServiceResult<BookingDto>.Failure($"Запись открыта не более чем на {_club.BookingHorizonDays} дней вперёд.");
        }
        if (!await _memberships.HasCoverageAtAsync(clientId, startUtc))
        {
            return ServiceResult<BookingDto>.Failure(
                "Тренировки входят в абонемент: на выбранную дату действующего абонемента нет.");
        }
        if (await _bookings.HasActiveSlotConflictAsync(trainerId, date, time, excludeId)) return ServiceResult<BookingDto>.Conflict(SlotTaken);
        if (await _bookings.HasUserSlotConflictAsync(clientId, date, time, excludeId)) return ServiceResult<BookingDto>.Conflict(ClientBusy);
        return null;
    }

    private ServiceResult<(DateOnly Date, TimeOnly Time)> ParseSchedule(string dateText, string timeText)
    {
        if (!TryDate(dateText, out var date))
        {
            return ServiceResult<(DateOnly, TimeOnly)>.Failure("Дата должна быть в формате YYYY-MM-DD.");
        }
        if (!TimeOnly.TryParseExact(timeText.Trim(), TimeFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out var time)
            || time.Minute != 0 || time.Hour < _club.OpenHour || time.Hour >= _club.CloseHour)
        {
            return ServiceResult<(DateOnly, TimeOnly)>.Failure(
                $"Тренировки начинаются в целый час с {_club.OpenHour:00}:00 до {_club.CloseHour - 1:00}:00.");
        }
        return ServiceResult<(DateOnly, TimeOnly)>.Success((date, time));
    }

    private static bool TryDate(string? text, out DateOnly date) =>
        DateOnly.TryParseExact(text?.Trim(), DateFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out date);

    private Task<int> CancelStaleAsync()
    {
        var now = _clock.LocalNow;
        return _bookings.CancelStalePendingAsync(DateOnly.FromDateTime(now), TimeOnly.FromDateTime(now));
    }

    private bool HasStarted(SessionBooking b) => _clock.ToUtc(b.SessionDate, b.TimeSlot) <= _clock.UtcNow;

    private bool CanClientChange(SessionBooking b) =>
        b.Status is BookingStatus.Pending or BookingStatus.Confirmed
        && _clock.ToUtc(b.SessionDate, b.TimeSlot) - _clock.UtcNow >= TimeSpan.FromHours(_club.CancellationCutoffHours);

    private ServiceResult<BookingDto> TooLate() => ServiceResult<BookingDto>.Failure(
        $"Отменить или перенести тренировку можно не позднее чем за {_club.CancellationCutoffHours} ч. Свяжитесь с тренером или ресепшеном.");

    private async Task NotifyCounterpartAsync(
        List<(User? To, string Title, string Text)> mails, CurrentUser caller, SessionBooking booking, string title, string text)
    {
        if (!caller.IsClient) await NotifyAsync(mails, booking.UserId, title, text);
        if (!caller.IsTrainer) await NotifyAsync(mails, booking.Trainer?.UserId, title, text);
    }

    private async Task NotifyAsync(List<(User? To, string Title, string Text)> mails, int? userId, string title, string text)
    {
        if (userId is not { } id) return;
        await _notifications.StageAsync(id, char.ToUpperInvariant(title[0]) + title[1..], text);
        mails.Add((await _users.GetByIdAsync(id), title, text));
    }

    private async Task SendAsync(List<(User? To, string Title, string Text)> mails)
    {
        foreach (var (to, title, text) in mails)
        {
            await _notifications.SendEmailAsync(to, title, text);
        }
    }

    private static ServiceResult<BookingDto> Missing() => ServiceResult<BookingDto>.NotFound("Запись не найдена.");

    private BookingDto ToDto(SessionBooking b) => new()
    {
        Id = b.Id,
        UserId = b.UserId,
        UserName = b.User?.Name ?? string.Empty,
        UserEmail = b.User?.Email ?? string.Empty,
        TrainerId = b.TrainerId,
        TrainerName = b.Trainer?.Name ?? string.Empty,
        TrainerSpecialization = b.Trainer?.Specialization ?? string.Empty,
        SessionDate = b.SessionDate.ToString(DateFormat, CultureInfo.InvariantCulture),
        TimeSlot = b.TimeSlot.ToString(TimeFormat, CultureInfo.InvariantCulture),
        SessionType = b.SessionType,
        Status = b.Status.ToString(),
        Notes = b.Notes,
        CreatedAt = UtcDates.Normalize(b.CreatedAt),
        HasStarted = HasStarted(b),
        CanClientChange = CanClientChange(b)
    };
}
