using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Diagnostics.HealthChecks;
using Microsoft.AspNetCore.Mvc;
using Microsoft.OpenApi;
using WorkReportSystem.Api.Middleware;
using WorkReportSystem.Application;
using WorkReportSystem.Application.Validators;
using WorkReportSystem.Infrastructure.Authentication;
using WorkReportSystem.Infrastructure;
using WorkReportSystem.Infrastructure.Pdf;
using WorkReportSystem.Infrastructure.Persistence;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddApplication();
builder.Services.AddInfrastructure(builder.Configuration, builder.Environment);
// 「その他」の作業区分コードは構成で指定する（正式コードが未確定のためコードに直書きしない）。
builder.Services.AddSingleton(sp => new OtherWorkTypeRule(
    sp.GetRequiredService<IConfiguration>().GetSection("OtherWorkTypeCodes").Get<string[]>()));

builder.Services.AddControllers()
    .AddJsonOptions(o => o.JsonSerializerOptions.UnmappedMemberHandling = JsonUnmappedMemberHandling.Disallow)
    .ConfigureApiBehaviorOptions(o => o.InvalidModelStateResponseFactory = context =>
    {
        // JSON として解釈できない場合は 400、値の検証エラーは 422。
        var malformed = context.ModelState.Any(x => x.Key.StartsWith('$') && x.Value!.Errors.Count > 0);
        var status = malformed ? StatusCodes.Status400BadRequest : StatusCodes.Status422UnprocessableEntity;
        var problem = new ValidationProblemDetails(context.ModelState)
        {
            Status = status,
            Type = malformed ? "urn:workreport:bad-request" : "urn:workreport:validation"
        };
        return new ObjectResult(problem) { StatusCode = status, ContentTypes = { "application/problem+json" } };
    });

builder.Services.AddProblemDetails();

builder.Services.AddOpenApi(options => options
    .AddSchemaTransformer((schema, context, _) =>
    {
        // 独自変換を付けた date 型は型情報が失われるため補う。
        if (context.JsonTypeInfo.Type == typeof(DateOnly?) && schema.Type is null)
            schema.Type = JsonSchemaType.String | JsonSchemaType.Null;
        return Task.CompletedTask;
    })
    .AddDocumentTransformer((document, _, _) =>
{
    document.Components ??= new OpenApiComponents();
    document.Components.SecuritySchemes ??= new Dictionary<string, IOpenApiSecurityScheme>();
    document.Components.SecuritySchemes["Bearer"] = new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http, Scheme = "bearer", BearerFormat = "JWT"
    };
    document.Security = [new OpenApiSecurityRequirement { [new OpenApiSecuritySchemeReference("Bearer", document)] = [] }];
    return Task.CompletedTask;
}));

builder.Services.AddHealthChecks().AddDbContextCheck<AppDbContext>("database", tags: ["ready"]);

var app = builder.Build();

if (!app.Services.GetRequiredService<OtherWorkTypeRule>().IsConfigured)
    app.Logger.LogWarning("OtherWorkTypeCodes が未設定のため、「その他」の自由入力必須チェックは行われません。");
if (string.Equals(app.Configuration["Auth:Provider"]?.Trim(), AuthProviders.LocalJwt, StringComparison.OrdinalIgnoreCase))
    app.Logger.LogWarning("認証プロバイダは LocalJwt（開発・検証専用）です。");

if (QuestPdfReportRenderer.ParseLicense(app.Configuration["Pdf:License"]) is null)
    app.Logger.LogWarning("Pdf:License が未設定のため、PDF 出力（PDF-01）は失敗します。");

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseStatusCodePages();
app.UseHttpsRedirection();

if (app.Environment.IsDevelopment())
    app.UseSwaggerUI(o => o.SwaggerEndpoint("/openapi/v1.json", "WorkReportSystem v1"));

app.UseAuthentication();
app.UseAuthorization();
app.UseMiddleware<UserSyncMiddleware>();

if (app.Environment.IsDevelopment())
    app.MapOpenApi().AllowAnonymous();

app.MapControllers();
app.MapHealthChecks("/health/live", new HealthCheckOptions { Predicate = _ => false }).AllowAnonymous();
app.MapHealthChecks("/health/ready", new HealthCheckOptions { Predicate = c => c.Tags.Contains("ready") }).AllowAnonymous();

app.Run();
