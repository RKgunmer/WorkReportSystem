using System.Net.Mail;
using System.Text.RegularExpressions;
using WorkReportSystem.Application.Models;

namespace WorkReportSystem.Application.Validators;

/// <summary>下書き・訂正に共通する桁数と形式の検証。NULL は許可する。</summary>
public static partial class CaseDraftValidator
{
    // 詳細な形式は未確定。「ハイフン許可」に従い数字とハイフンのみとする。
    [GeneratedRegex(@"^[0-9-]+\z")]
    private static partial Regex PhonePattern();

    // PostalCode と PrefectureCode は varchar / char 列のため、ASCII の印字可能文字だけを許可する。
    [GeneratedRegex(@"^[\x20-\x7E]*\z")]
    private static partial Regex AsciiPattern();

    /// <summary>
    /// 空文字・空白のみを NULL にしてから検証し、保存してよい値を返す。
    /// 空文字の PrefectureCode は FK 違反になる。マスタ存在確認は呼び出し側で行う。
    /// </summary>
    public static CaseInput NormalizeAndValidate(CaseInput input)
    {
        var normalized = new CaseInput(
            InputNormalizer.BlankToNull(input.CustomerName), InputNormalizer.BlankToNull(input.CustomerDepartment), InputNormalizer.BlankToNull(input.CustomerPosition), InputNormalizer.BlankToNull(input.CustomerContactName),
            InputNormalizer.BlankToNull(input.PostalCode), InputNormalizer.BlankToNull(input.PrefectureCode), InputNormalizer.BlankToNull(input.CityAddress),
            InputNormalizer.BlankToNull(input.PhoneNumber), InputNormalizer.BlankToNull(input.FaxNumber), InputNormalizer.BlankToNull(input.EmailAddress));
        Validate(normalized);
        return normalized;
    }

    private static void Validate(CaseInput input)
    {
        var e = new ValidationErrors();
        e.MaxLength("customerName", input.CustomerName, 200);
        e.MaxLength("customerDepartment", input.CustomerDepartment, 100);
        e.MaxLength("customerPosition", input.CustomerPosition, 100);
        e.MaxLength("customerContactName", input.CustomerContactName, 100);
        e.MaxLength("postalCode", input.PostalCode, 8);
        e.MaxLength("prefectureCode", input.PrefectureCode, 2);
        e.MaxLength("cityAddress", input.CityAddress, 300);
        e.MaxLength("phoneNumber", input.PhoneNumber, 30);
        e.MaxLength("faxNumber", input.FaxNumber, 30);
        e.MaxLength("emailAddress", input.EmailAddress, 254);

        if (!string.IsNullOrEmpty(input.PhoneNumber) && !PhonePattern().IsMatch(input.PhoneNumber))
            e.Add("phoneNumber", "電話番号の形式が正しくありません。");
        if (!string.IsNullOrEmpty(input.FaxNumber) && !PhonePattern().IsMatch(input.FaxNumber))
            e.Add("faxNumber", "FAX番号の形式が正しくありません。");
        if (!string.IsNullOrEmpty(input.EmailAddress) &&
            !(MailAddress.TryCreate(input.EmailAddress, out var mail) && mail.Address == input.EmailAddress))
            e.Add("emailAddress", "メールアドレスの形式が正しくありません。");

        if (input.PostalCode is not null && !AsciiPattern().IsMatch(input.PostalCode))
            e.Add("postalCode", "半角で入力してください。");
        if (input.PrefectureCode is not null && !AsciiPattern().IsMatch(input.PrefectureCode))
            e.Add("prefectureCode", "半角で入力してください。");

        e.ThrowIfAny();
    }
}
