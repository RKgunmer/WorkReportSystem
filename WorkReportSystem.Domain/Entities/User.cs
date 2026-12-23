namespace WorkReportSystem.Domain.Entities;

public class User
{
    /// <summary>Entra ID の object ID。</summary>
    public Guid UserId { get; set; }
    public string DisplayName { get; set; } = null!;
    public string? Email { get; set; }
    public bool IsActive { get; set; } = true;
}
