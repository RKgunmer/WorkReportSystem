using Microsoft.AspNetCore.Mvc;
using WorkReportSystem.Application.Models;
using WorkReportSystem.Application.Validators;

namespace WorkReportSystem.Api.DTOs;

/// <summary>CASE-01 のクエリ。型に変換できない値は 422。</summary>
public class CaseSearchRequest
{
    [FromQuery(Name = "keyword")] public string? Keyword { get; init; }
    [FromQuery(Name = "from")] public DateOnly? From { get; init; }
    [FromQuery(Name = "to")] public DateOnly? To { get; init; }
    [FromQuery(Name = "status")] public string? Status { get; init; }
    [FromQuery(Name = "workTypeCode")] public string? WorkTypeCode { get; init; }
    [FromQuery(Name = "prefectureCode")] public string? PrefectureCode { get; init; }
    [FromQuery(Name = "includeVoided")] public bool? IncludeVoided { get; init; }
    [FromQuery(Name = "page")] public int? Page { get; init; }
    [FromQuery(Name = "pageSize")] public int? PageSize { get; init; }
    [FromQuery(Name = "sort")] public string? Sort { get; init; }

    public CaseSearchQuery ToQuery() => new(
        Keyword, From, To, Status, WorkTypeCode, PrefectureCode,
        IncludeVoided ?? false, Page ?? 1, PageSize ?? CaseSearchValidator.DefaultPageSize, Sort);
}

/// <summary>CASE-05 のクエリ。</summary>
public class CaseReportsRequest
{
    [FromQuery(Name = "includeVoided")] public bool? IncludeVoided { get; init; }
    [FromQuery(Name = "page")] public int? Page { get; init; }
    [FromQuery(Name = "pageSize")] public int? PageSize { get; init; }
    [FromQuery(Name = "sort")] public string? Sort { get; init; }

    public CaseReportsQuery ToQuery() => new(
        IncludeVoided ?? false, Page ?? 1, PageSize ?? CaseSearchValidator.DefaultPageSize, Sort);
}
