using GymManagementApi.Models;

namespace GymManagementApi.DTOs;

public class CreateMembershipDto
{
    /// <summary>Administrators may buy for a client; clients always buy for themselves.</summary>
    public int UserId { get; set; }

    public MembershipType Type { get; set; }

    /// <summary>Optional delayed start, honoured only when the client has no current pass.</summary>
    public DateTime? StartDate { get; set; }

    /// <summary>Administrator only: the money was taken at the reception desk.</summary>
    public bool PayAtReception { get; set; }
}

public class UpdateMembershipDto
{
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public MembershipType Type { get; set; }
    public MembershipStatus Status { get; set; }
}

public class MembershipDto
{
    public int Id { get; set; }
    public int UserId { get; set; }
    public string UserName { get; set; } = string.Empty;
    public string UserEmail { get; set; } = string.Empty;
    public DateTime StartDate { get; set; }
    public DateTime EndDate { get; set; }
    public string Type { get; set; } = string.Empty;
    public string Status { get; set; } = string.Empty;

    /// <summary>The pass is paid for but has not started yet.</summary>
    public bool IsUpcoming { get; set; }

    public DateTime? FrozenAt { get; set; }
    public int FreezeCount { get; set; }
    public decimal PricePaid { get; set; }
}
