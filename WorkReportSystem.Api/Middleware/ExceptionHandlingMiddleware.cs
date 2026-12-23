using Microsoft.AspNetCore.Mvc;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using WorkReportSystem.Application.Exceptions;

namespace WorkReportSystem.Api.Middleware;

public class ExceptionHandlingMiddleware(RequestDelegate next, ILogger<ExceptionHandlingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex) when (!context.Response.HasStarted && !context.RequestAborted.IsCancellationRequested)
        {
            var problem = ToProblem(ex);
            if (problem.Status == StatusCodes.Status500InternalServerError)
                logger.LogError(ex, "Unhandled exception");

            context.Response.StatusCode = problem.Status!.Value;
            // 実行時の型で出力して errors などの派生プロパティも含める。
            await context.Response.WriteAsJsonAsync(
                problem, problem.GetType(), options: null, contentType: "application/problem+json");
        }
    }

    private static ProblemDetails ToProblem(Exception ex) => ex switch
    {
        ValidationFailedException v => new ValidationProblemDetails(v.Errors)
        {
            Status = StatusCodes.Status422UnprocessableEntity, Title = v.Message, Type = "urn:workreport:validation"
        },
        NotFoundException => Problem(404, "not-found", ex.Message),
        ForbiddenException => Problem(403, "forbidden", ex.Message),
        ConcurrencyConflictException => Problem(409, "concurrency-conflict", ex.Message),
        DbUpdateConcurrencyException => Problem(409, "concurrency-conflict", new ConcurrencyConflictException().Message),
        InvalidStateException => Problem(409, "invalid-state", ex.Message),
        SequenceExhaustedException => Problem(409, "sequence-exhausted", ex.Message),
        DbUpdateException { InnerException: SqlException { Number: 2601 or 2627 } } =>
            Problem(409, "duplicate", "同じキーのデータが既に存在します。"),
        FeatureNotImplementedException => Problem(501, "not-implemented", ex.Message),
        BadHttpRequestException bad => Problem(bad.StatusCode, "bad-request", "リクエストが不正です。"),
        _ => Problem(500, "internal", "サーバー内部でエラーが発生しました。")
    };

    private static ProblemDetails Problem(int status, string type, string title) =>
        new() { Status = status, Type = $"urn:workreport:{type}", Title = title };
}
