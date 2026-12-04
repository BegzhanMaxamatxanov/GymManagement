using GymManagementApi.DTOs;
using GymManagementApi.Models;

namespace GymManagementApi.Services;

public static class UserMapping
{
    public static T FillAuth<T>(this T dto, User user) where T : AuthResponseDto
    {
        dto.UserId = user.Id;
        dto.Name = user.Name;
        dto.Email = user.Email;
        dto.PhoneNumber = user.PhoneNumber;
        dto.IsPhoneVerified = user.IsPhoneVerified;
        dto.IsEmailVerified = user.IsEmailVerified;
        dto.IsRegistrationCompleted = user.IsRegistrationCompleted;
        dto.TwoFactorEnabled = user.TwoFactorEnabled;
        dto.Role = user.Role.ToString();
        dto.Balance = user.Balance;
        dto.TrainerApprovalStatus = user.TrainerApprovalStatus.ToString();
        dto.RequestedSpecialization = user.RequestedSpecialization;
        dto.RequestedExperienceYears = user.RequestedExperienceYears;
        return dto;
    }

    public static UserSummaryDto ToSummary(this User u, DateTime? now = null)
    {
        var pass = now == null
            ? null
            : u.Memberships
                .Where(m => m.Status is MembershipStatus.Active or MembershipStatus.Frozen && m.StartDate <= now && m.EndDate >= now)
                .OrderByDescending(m => m.EndDate)
                .FirstOrDefault();

        return new UserSummaryDto
        {
            Id = u.Id,
            Name = u.Name,
            Email = u.Email,
            PhoneNumber = u.PhoneNumber,
            IsPhoneVerified = u.IsPhoneVerified,
            IsEmailVerified = u.IsEmailVerified,
            IsRegistrationCompleted = u.IsRegistrationCompleted,
            TwoFactorEnabled = u.TwoFactorEnabled,
            IsBlocked = u.IsBlocked,
            Role = u.Role.ToString(),
            Balance = u.Balance,
            CreatedAt = u.CreatedAt,
            ActiveMembershipType = pass?.Type.ToString(),
            ActiveMembershipStatus = pass?.Status.ToString(),
            BookingsCount = u.SessionBookings.Count,
            TrainerApprovalStatus = u.TrainerApprovalStatus.ToString(),
            RequestedSpecialization = u.RequestedSpecialization,
            RequestedExperienceYears = u.RequestedExperienceYears,
            RequestedBio = u.RequestedBio,
            TrainerRequestedAt = u.TrainerRequestedAt
        };
    }
}
