namespace GymManagementApi.Models;

/// <summary>A coaching discipline offered in forms. Coach cards keep the name, so removing an entry never changes them.</summary>
public class Specialization
{
    public int Id { get; set; }
    public string Name { get; set; } = string.Empty;
}
