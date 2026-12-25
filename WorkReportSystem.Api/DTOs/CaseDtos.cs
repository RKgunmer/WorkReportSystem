using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Api.DTOs;

/// <summary>編集禁止項目（CaseId、CaseNo、CreatedBy、CreatedAt、RegisteredAt）は定義しない。未知の項目は 400。</summary>
public class CreateCaseRequest
{
    public string? CustomerName { get; init; }
    public string? CustomerDepartment { get; init; }
    public string? CustomerPosition { get; init; }
    public string? CustomerContactName { get; init; }
    public string? PostalCode { get; init; }
    public string? PrefectureCode { get; init; }
    public string? CityAddress { get; init; }
    public string? PhoneNumber { get; init; }
    public string? FaxNumber { get; init; }
    public string? EmailAddress { get; init; }

    public CaseInput ToInput() => new(
        CustomerName, CustomerDepartment, CustomerPosition, CustomerContactName,
        PostalCode, PrefectureCode, CityAddress, PhoneNumber, FaxNumber, EmailAddress);
}

/// <summary>CASE-03 の応答。日時は JST (+09:00)、RowVersion は Base64。</summary>
public record CreateCaseResponse(
    Guid CaseId, string? CaseNo, string Status, DateTimeOffset CreatedAt, DateTimeOffset UpdatedAt, string RowVersion)
{
    public static CreateCaseResponse From(CaseDetailModel model) => new(
        model.CaseId, model.CaseNo, model.Status, model.CreatedAt, model.UpdatedAt, model.RowVersion);
}


/// <summary>
/// CASE-04 の PATCH 入力。JSON に含まれた項目だけを変更し、null か空文字はクリアする。
/// セッターは項目が含まれる場合にだけ呼ばれる。
/// </summary>
public class UpdateCaseDraftRequest
{
    private readonly HashSet<string> _specified = [];
    private string? _customerName, _customerDepartment, _customerPosition, _customerContactName,
        _postalCode, _prefectureCode, _cityAddress, _phoneNumber, _faxNumber, _emailAddress;

    public string? CustomerName { get => _customerName; set => Set(ref _customerName, value, nameof(CaseInput.CustomerName)); }
    public string? CustomerDepartment { get => _customerDepartment; set => Set(ref _customerDepartment, value, nameof(CaseInput.CustomerDepartment)); }
    public string? CustomerPosition { get => _customerPosition; set => Set(ref _customerPosition, value, nameof(CaseInput.CustomerPosition)); }
    public string? CustomerContactName { get => _customerContactName; set => Set(ref _customerContactName, value, nameof(CaseInput.CustomerContactName)); }
    public string? PostalCode { get => _postalCode; set => Set(ref _postalCode, value, nameof(CaseInput.PostalCode)); }
    public string? PrefectureCode { get => _prefectureCode; set => Set(ref _prefectureCode, value, nameof(CaseInput.PrefectureCode)); }
    public string? CityAddress { get => _cityAddress; set => Set(ref _cityAddress, value, nameof(CaseInput.CityAddress)); }
    public string? PhoneNumber { get => _phoneNumber; set => Set(ref _phoneNumber, value, nameof(CaseInput.PhoneNumber)); }
    public string? FaxNumber { get => _faxNumber; set => Set(ref _faxNumber, value, nameof(CaseInput.FaxNumber)); }
    public string? EmailAddress { get => _emailAddress; set => Set(ref _emailAddress, value, nameof(CaseInput.EmailAddress)); }
    public string? ExpectedRowVersion { get; set; }

    public CasePatch ToPatch() => new(
        new CaseInput(
            CustomerName, CustomerDepartment, CustomerPosition, CustomerContactName,
            PostalCode, PrefectureCode, CityAddress, PhoneNumber, FaxNumber, EmailAddress),
        _specified);

    private void Set(ref string? field, string? value, string name)
    {
        field = value;
        _specified.Add(name);
    }
}

/// <summary>CASE-04 の応答。日時は JST (+09:00)、RowVersion は Base64。</summary>
public record UpdateCaseDraftResponse(Guid CaseId, string Status, DateTimeOffset UpdatedAt, string RowVersion)
{
    public static UpdateCaseDraftResponse From(CaseUpdateResult result) => new(
        result.CaseId, result.Status, result.UpdatedAt, result.RowVersion);
}

/// <summary>CASE-06 の PATCH 入力。部分更新の扱いと編集できる項目は CASE-04 と同じ。</summary>
public class CorrectCaseRequest : UpdateCaseDraftRequest;
