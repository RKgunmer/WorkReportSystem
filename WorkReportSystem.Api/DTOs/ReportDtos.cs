using System.Text.Json;
using System.Text.Json.Serialization;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Api.DTOs;

public class CreateReportRequest
{
    [JsonConverter(typeof(BlankableDateOnlyConverter))]
    public DateOnly? WorkStartDate { get; init; }
    [JsonConverter(typeof(BlankableDateOnlyConverter))]
    public DateOnly? WorkEndDate { get; init; }
    public string? MachineName { get; init; }
    public string? SerialNumber { get; init; }
    public string? ManufactureYearMonth { get; init; }
    public string? ControlBoxType { get; init; }
    public string? ControlBoxModel { get; init; }
    public string? WorkConditions { get; init; }
    public string? RequestDetails { get; init; }
    public string? WorkDetails { get; init; }
    public string? Symptom { get; init; }
    public string? Cause { get; init; }
    public string? ActionTaken { get; init; }
    public string? FollowUp { get; init; }
    public string? PrivateMemo { get; init; }
    public List<WorkTypeInput>? WorkTypes { get; init; }

    public ReportInput ToInput() => new(
        WorkStartDate, WorkEndDate, MachineName, SerialNumber, ManufactureYearMonth,
        ControlBoxType, ControlBoxModel, WorkConditions, RequestDetails, WorkDetails,
        Symptom, Cause, ActionTaken, FollowUp, PrivateMemo, WorkTypes);
}

/// <summary>
/// REPORT-03 の PATCH 入力。JSON に含まれた項目だけを変更し、null か空文字はクリアする。
/// セッターは項目が含まれる場合にだけ呼ばれる。編集禁止項目は定義しない（未知の項目は 400）。
/// </summary>
public class UpdateReportDraftRequest
{
    private readonly HashSet<string> _specified = [];
    private DateOnly? _workStartDate, _workEndDate;
    private string? _machineName, _serialNumber, _manufactureYearMonth, _controlBoxType, _controlBoxModel,
        _workConditions, _requestDetails, _workDetails, _symptom, _cause, _actionTaken, _followUp, _privateMemo;
    private List<WorkTypeInput>? _workTypes;

    [JsonConverter(typeof(BlankableDateOnlyConverter))]
    public DateOnly? WorkStartDate { get => _workStartDate; set => Set(ref _workStartDate, value, nameof(ReportInput.WorkStartDate)); }
    [JsonConverter(typeof(BlankableDateOnlyConverter))]
    public DateOnly? WorkEndDate { get => _workEndDate; set => Set(ref _workEndDate, value, nameof(ReportInput.WorkEndDate)); }
    public string? MachineName { get => _machineName; set => Set(ref _machineName, value, nameof(ReportInput.MachineName)); }
    public string? SerialNumber { get => _serialNumber; set => Set(ref _serialNumber, value, nameof(ReportInput.SerialNumber)); }
    public string? ManufactureYearMonth { get => _manufactureYearMonth; set => Set(ref _manufactureYearMonth, value, nameof(ReportInput.ManufactureYearMonth)); }
    public string? ControlBoxType { get => _controlBoxType; set => Set(ref _controlBoxType, value, nameof(ReportInput.ControlBoxType)); }
    public string? ControlBoxModel { get => _controlBoxModel; set => Set(ref _controlBoxModel, value, nameof(ReportInput.ControlBoxModel)); }
    public string? WorkConditions { get => _workConditions; set => Set(ref _workConditions, value, nameof(ReportInput.WorkConditions)); }
    public string? RequestDetails { get => _requestDetails; set => Set(ref _requestDetails, value, nameof(ReportInput.RequestDetails)); }
    public string? WorkDetails { get => _workDetails; set => Set(ref _workDetails, value, nameof(ReportInput.WorkDetails)); }
    public string? Symptom { get => _symptom; set => Set(ref _symptom, value, nameof(ReportInput.Symptom)); }
    public string? Cause { get => _cause; set => Set(ref _cause, value, nameof(ReportInput.Cause)); }
    public string? ActionTaken { get => _actionTaken; set => Set(ref _actionTaken, value, nameof(ReportInput.ActionTaken)); }
    public string? FollowUp { get => _followUp; set => Set(ref _followUp, value, nameof(ReportInput.FollowUp)); }
    public string? PrivateMemo { get => _privateMemo; set => Set(ref _privateMemo, value, nameof(ReportInput.PrivateMemo)); }
    public List<WorkTypeInput>? WorkTypes { get => _workTypes; set => Set(ref _workTypes, value, nameof(ReportInput.WorkTypes)); }
    public string? ExpectedRowVersion { get; set; }

    public ReportPatch ToPatch() => new(
        new ReportInput(
            WorkStartDate, WorkEndDate, MachineName, SerialNumber, ManufactureYearMonth,
            ControlBoxType, ControlBoxModel, WorkConditions, RequestDetails, WorkDetails,
            Symptom, Cause, ActionTaken, FollowUp, PrivateMemo, WorkTypes),
        _specified);

    private void Set<T>(ref T field, T value, string name)
    {
        field = value;
        _specified.Add(name);
    }
}

/// <summary>空文字・空白のみを null（クリア）として受け付ける date 型の変換。形式の誤りは 400。</summary>
public class BlankableDateOnlyConverter : JsonConverter<DateOnly?>
{
    public override DateOnly? Read(ref Utf8JsonReader reader, Type typeToConvert, JsonSerializerOptions options)
    {
        if (reader.TokenType == JsonTokenType.String && string.IsNullOrWhiteSpace(reader.GetString()))
            return null;
        return JsonSerializer.Deserialize<DateOnly>(ref reader, options);
    }

    public override void Write(Utf8JsonWriter writer, DateOnly? value, JsonSerializerOptions options) =>
        JsonSerializer.Serialize(writer, value, options);
}

/// <summary>REPORT-05 の PATCH 入力。部分更新の扱いと編集できる項目は REPORT-03 と同じ。</summary>
public class CorrectReportRequest : UpdateReportDraftRequest;

/// <summary>REPORT-03 の応答。日時は JST (+09:00)、RowVersion は Base64。</summary>
public record UpdateReportDraftResponse(Guid ReportId, string Status, DateTimeOffset UpdatedAt, string RowVersion)
{
    public static UpdateReportDraftResponse From(ReportUpdateResult x) => new(x.ReportId, x.Status, x.UpdatedAt, x.RowVersion);
}

public class RegisterReportRequest
{
    public string? ExpectedRowVersion { get; init; }
    /// <summary>親が Draft（初回本登録）の場合に指定する。</summary>
    public string? ExpectedCaseRowVersion { get; init; }
}

public class VoidReportRequest
{
    public string? ExpectedRowVersion { get; init; }
    /// <summary>無効化理由。必須、500 文字以内。</summary>
    public string? Reason { get; init; }
}


/// <summary>REPORT-01 の応答。日時は JST (+09:00)、RowVersion は Base64。</summary>
public record CreateReportResponse(
    Guid ReportId, Guid CaseId, string? ReportNo, string Status, int ReportVersion,
    DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string RowVersion)
{
    public static CreateReportResponse From(ReportDetailModel x) => new(
        x.ReportId, x.CaseId, x.ReportNo, x.Status, x.ReportVersion, x.CreatedAt, x.UpdatedAt, x.RowVersion);
}