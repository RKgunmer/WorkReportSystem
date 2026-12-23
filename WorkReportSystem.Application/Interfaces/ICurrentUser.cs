namespace WorkReportSystem.Application.Interfaces;

/// <summary>検証済み JWT から得る操作利用者。</summary>
public interface ICurrentUser
{
    Guid UserId { get; }
    string? DisplayName { get; }
    string? Email { get; }
    bool IsAdmin { get; }
}
