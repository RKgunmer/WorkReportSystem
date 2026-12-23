namespace WorkReportSystem.Domain.Entities;

/// <summary>DDL v4 の CHECK 制約で許可される状態コード。Voided は Reports のみ。</summary>
public static class RecordStatus
{
    public const string Draft = "Draft";
    public const string Registered = "Registered";
    public const string Voided = "Voided";
}
