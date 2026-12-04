namespace GymManagementApi.Models;

/// <summary>A sellable tariff. Prices are copied into the purchase, so editing a tariff never rewrites history.</summary>
public class MembershipPlan
{
    public int Id { get; set; }
    public MembershipType Type { get; set; }
    public string Name { get; set; } = string.Empty;
    public int DurationMonths { get; set; }
    public decimal Price { get; set; }
    public bool IsActive { get; set; } = true;
}
