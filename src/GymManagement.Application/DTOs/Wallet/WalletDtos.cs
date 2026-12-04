namespace GymManagementApi.DTOs;

public class TopUpWalletDto
{
    public decimal Amount { get; set; }
    public string? Description { get; set; }
}

public class WalletDto
{
    public decimal Balance { get; set; }
    public List<WalletTransactionDto> Transactions { get; set; } = new();
}

public class WalletTransactionDto
{
    public int Id { get; set; }
    public decimal Amount { get; set; }
    public string Description { get; set; } = string.Empty;
    public string Type { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; }
}
