namespace GymManagementApi.Models;

/// <summary>State of a user's request to become a coach.</summary>
public enum TrainerApprovalStatus
{
    None,
    Pending,
    Approved,
    Rejected
}

/// <summary>Outcome of a turnstile pass attempt.</summary>
public enum CheckInStatus
{
    Granted,
    Denied
}

/// <summary>Reason a wallet balance changed. <see cref="Reception"/> exists only in historical rows.</summary>
public enum WalletTransactionType
{
    TopUp,
    Purchase,
    Refund,
    Reception
}

/// <summary>How the club received (or returned) money.</summary>
public enum PaymentMethod
{
    Wallet,
    Reception
}
