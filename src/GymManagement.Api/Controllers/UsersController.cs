using System.Security.Claims;
using System.Security.Cryptography;
using GymManagementApi.DTOs;
using GymManagementApi.Models;
using GymManagementApi.Repositories.Interfaces;
using GymManagementApi.Services;
using GymManagementApi.Services.Interfaces;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;

namespace GymManagementApi.Controllers;

[ApiController]
[Route("api/users")]
[Authorize(Roles = "Admin")]
public class UsersController : ControllerBase
{
    private const string InviteAlphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";

    private readonly IUserRepository _userRepository;
    private readonly ITrainerRepository _trainerRepository;
    private readonly IStaffInviteRepository _staffInviteRepository;
    private readonly IAuthService _authService;

    public UsersController(
        IUserRepository userRepository,
        ITrainerRepository trainerRepository,
        IStaffInviteRepository staffInviteRepository,
        IAuthService authService)
    {
        _userRepository = userRepository;
        _trainerRepository = trainerRepository;
        _staffInviteRepository = staffInviteRepository;
        _authService = authService;
    }

    private int CurrentUserId =>
        int.TryParse(User.FindFirstValue(ClaimTypes.NameIdentifier), out var id) ? id : 0;

    [HttpGet]
    public async Task<ActionResult<IEnumerable<UserSummaryDto>>> GetAll()
    {
        var now = DateTime.UtcNow;
        var users = await _userRepository.GetAllWithDetailsAsync();

        var result = users.Select(u =>
        {
            var activePass = u.Memberships
                .Where(m =>
                {
                    var endUtc = m.EndDate.Kind == DateTimeKind.Local ? m.EndDate.ToUniversalTime() : DateTime.SpecifyKind(m.EndDate, DateTimeKind.Utc);
                    return (m.Status == MembershipStatus.Active || m.Status == MembershipStatus.Frozen) && endUtc >= now;
                })
                .OrderByDescending(m => m.EndDate)
                .FirstOrDefault();

            return MapUserSummary(
                u,
                activePass?.Type.ToString(),
                activePass?.Status.ToString(),
                u.SessionBookings.Count);
        });

        return Ok(result);
    }

    [HttpPost("staff")]
    public async Task<ActionResult<UserSummaryDto>> CreateStaff([FromBody] CreateStaffAccountDto dto)
    {
        var result = await _authService.CreateStaffAccountAsync(dto);
        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Staff creation failed.", result.ValidationErrors));
        }

        return StatusCode(result.StatusCode, result.Data);
    }

    [HttpGet("invites")]
    public async Task<ActionResult<IEnumerable<StaffInviteDto>>> GetInvites()
    {
        var invites = await _staffInviteRepository.GetAllAsync();
        return Ok(invites.Select(MapInviteToDto));
    }

    [HttpPost("invites")]
    public async Task<ActionResult<StaffInviteDto>> CreateInvite([FromBody] CreateStaffInviteDto dto)
    {
        if (dto.Role != UserRole.Trainer && dto.Role != UserRole.Admin)
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "Инвайт-код можно создать только для роли Trainer или Admin."));
        }

        if (dto.MaxUses < 1 || dto.MaxUses > 100)
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "Количество использований должно быть от 1 до 100."));
        }

        if (dto.ExpiresInDays.HasValue && (dto.ExpiresInDays.Value < 1 || dto.ExpiresInDays.Value > 365))
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "Срок действия кода должен быть от 1 до 365 дней."));
        }

        var admin = await _userRepository.GetByIdAsync(CurrentUserId);
        var prefix = dto.Role == UserRole.Admin ? "ADM" : "TRN";
        var suffix = RandomNumberGenerator.GetString(InviteAlphabet, 6);

        var invite = new StaffInvite
        {
            Code = $"{prefix}-{suffix}",
            Role = dto.Role,
            Note = (dto.Note ?? string.Empty).Trim(),
            MaxUses = dto.MaxUses,
            UsedCount = 0,
            IsActive = true,
            CreatedByUserId = CurrentUserId > 0 ? CurrentUserId : null,
            CreatedByName = admin?.Name ?? "Admin",
            CreatedAt = DateTime.UtcNow,
            ExpiresAt = dto.ExpiresInDays.HasValue ? DateTime.UtcNow.AddDays(dto.ExpiresInDays.Value) : null
        };

        await _staffInviteRepository.AddAsync(invite);
        await _staffInviteRepository.SaveChangesAsync();

        return StatusCode(StatusCodes.Status201Created, MapInviteToDto(invite));
    }

    [HttpDelete("invites/{id:int}")]
    public async Task<IActionResult> DeleteInvite(int id)
    {
        var invite = await _staffInviteRepository.GetByIdAsync(id);
        if (invite == null)
        {
            return NotFound(new ErrorResponse(StatusCodes.Status404NotFound, $"Инвайт-код с ID '{id}' не найден."));
        }

        await _staffInviteRepository.DeleteAsync(invite);
        await _staffInviteRepository.SaveChangesAsync();

        return Ok(new { message = "Инвайт-код отозван и удалён." });
    }

    [HttpPut("{id:int}/role")]
    public async Task<ActionResult<UserSummaryDto>> UpdateRole(int id, [FromBody] UpdateUserRoleDto dto)
    {
        if (!Enum.IsDefined(typeof(UserRole), dto.Role))
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "Некорректная роль пользователя."));
        }

        if (id == CurrentUserId && dto.Role != UserRole.Admin)
        {
            return BadRequest(new ErrorResponse(StatusCodes.Status400BadRequest, "Вы не можете снять права администратора со своего аккаунта."));
        }

        var user = await _userRepository.GetByIdAsync(id);
        if (user == null)
        {
            return NotFound(new ErrorResponse(StatusCodes.Status404NotFound, $"Пользователь с ID '{id}' не найден."));
        }

        user.Role = dto.Role;

        if (dto.Role == UserRole.Trainer)
        {
            user.TrainerApprovalStatus = "Approved";
            await EnsureTrainerCardLinkedAsync(user);
        }
        else
        {
            await UnlinkTrainerCardAsync(user.Id);
        }

        await _userRepository.SaveChangesAsync();

        return Ok(MapUserSummary(user));
    }

    [HttpPost("{id:int}/approve-trainer")]
    public async Task<ActionResult<UserSummaryDto>> ApproveTrainer(int id)
    {
        var result = await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var user = await _userRepository.GetByIdForUpdateAsync(id);
            if (user == null)
            {
                return ServiceResult<UserSummaryDto>.Failure($"Пользователь с ID '{id}' не найден.", StatusCodes.Status404NotFound);
            }

            if (!user.IsRegistrationCompleted)
            {
                return ServiceResult<UserSummaryDto>.Failure("Пользователь ещё не подтвердил Email и не завершил регистрацию.", StatusCodes.Status400BadRequest);
            }

            user.Role = UserRole.Trainer;
            user.TrainerApprovalStatus = "Approved";
            await EnsureTrainerCardLinkedAsync(user);
            await _userRepository.SaveChangesAsync();

            return ServiceResult<UserSummaryDto>.Success(MapUserSummary(user));
        }, r => r.IsSuccess);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Не удалось одобрить заявку."));
        }

        return Ok(result.Data);
    }

    [HttpPost("{id:int}/reject-trainer")]
    public async Task<ActionResult<UserSummaryDto>> RejectTrainer(int id)
    {
        var result = await _userRepository.ExecuteInTransactionAsync(async () =>
        {
            var user = await _userRepository.GetByIdForUpdateAsync(id);
            if (user == null)
            {
                return ServiceResult<UserSummaryDto>.Failure($"Пользователь с ID '{id}' не найден.", StatusCodes.Status404NotFound);
            }

            if (user.Role == UserRole.Trainer)
            {
                return ServiceResult<UserSummaryDto>.Failure("Пользователь уже является действующим тренером.", StatusCodes.Status400BadRequest);
            }

            user.TrainerApprovalStatus = "Rejected";
            await _userRepository.SaveChangesAsync();

            return ServiceResult<UserSummaryDto>.Success(MapUserSummary(user));
        }, r => r.IsSuccess);

        if (!result.IsSuccess)
        {
            return StatusCode(result.StatusCode, new ErrorResponse(result.StatusCode, result.ErrorMessage ?? "Не удалось отклонить заявку."));
        }

        return Ok(result.Data);
    }

    private async Task EnsureTrainerCardLinkedAsync(User user)
    {
        var existingByUser = await _trainerRepository.GetByUserIdAsync(user.Id);
        if (existingByUser != null)
        {
            return;
        }

        var byName = await _trainerRepository.GetByNameAsync(user.Name);
        if (byName != null)
        {
            var tracked = await _trainerRepository.GetByIdTrackingAsync(byName.Id);
            if (tracked != null && !tracked.UserId.HasValue)
            {
                tracked.UserId = user.Id;
                return;
            }
        }

        var spec = string.IsNullOrWhiteSpace(user.RequestedSpecialization)
            ? "Personal Training & Strength"
            : user.RequestedSpecialization.Trim();
        var exp = user.RequestedExperienceYears > 0 ? user.RequestedExperienceYears : 3;
        var bio = string.IsNullOrWhiteSpace(user.RequestedBio)
            ? "Сертифицированный тренер APEX GYM."
            : user.RequestedBio.Trim();

        await _trainerRepository.AddAsync(new Trainer
        {
            Name = user.Name,
            Specialization = spec,
            ExperienceYears = exp,
            ImageUrl = "/images/coaches/alex.jpg",
            Bio = bio,
            Rating = 5.0,
            SessionsCount = 0,
            ReviewsCount = 0,
            UserId = user.Id
        });
    }

    private async Task UnlinkTrainerCardAsync(int userId)
    {
        var linkedTrainer = await _trainerRepository.GetByUserIdAsync(userId);
        if (linkedTrainer == null) return;

        var tracked = await _trainerRepository.GetByIdTrackingAsync(linkedTrainer.Id);
        if (tracked != null)
        {
            tracked.UserId = null;
        }
    }

    private static UserSummaryDto MapUserSummary(
        User u,
        string? activeMembershipType = null,
        string? activeMembershipStatus = null,
        int bookingsCount = 0) => new()
    {
        Id = u.Id,
        Name = u.Name,
        Email = u.Email,
        PhoneNumber = u.PhoneNumber,
        IsPhoneVerified = u.IsPhoneVerified,
        IsEmailVerified = u.IsEmailVerified,
        IsRegistrationCompleted = u.IsRegistrationCompleted,
        TwoFactorEnabled = u.TwoFactorEnabled,
        Role = u.Role.ToString(),
        Balance = u.Balance,
        CreatedAt = u.CreatedAt,
        ActiveMembershipType = activeMembershipType,
        ActiveMembershipStatus = activeMembershipStatus,
        BookingsCount = bookingsCount,
        TrainerApprovalStatus = u.TrainerApprovalStatus,
        RequestedSpecialization = u.RequestedSpecialization,
        RequestedExperienceYears = u.RequestedExperienceYears,
        RequestedBio = u.RequestedBio,
        TrainerRequestedAt = u.TrainerRequestedAt
    };

    private static StaffInviteDto MapInviteToDto(StaffInvite i) => new()
    {
        Id = i.Id,
        Code = i.Code,
        Role = i.Role.ToString(),
        Note = i.Note,
        MaxUses = i.MaxUses,
        UsedCount = i.UsedCount,
        IsActive = i.IsActive,
        CreatedByName = i.CreatedByName,
        UsedByEmail = i.UsedByEmail,
        CreatedAt = i.CreatedAt,
        ExpiresAt = i.ExpiresAt,
        UsedAt = i.UsedAt
    };
}
