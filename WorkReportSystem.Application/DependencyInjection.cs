using Microsoft.Extensions.DependencyInjection;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Application.Services;

namespace WorkReportSystem.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services) => services
        .AddSingleton(TimeProvider.System)
        .AddScoped<IUserSyncService, UserSyncService>()
        .AddScoped<IUserService, UserService>()
        .AddScoped<ICaseService, CaseService>()
        .AddScoped<IReportService, ReportService>()
        .AddScoped<IDraftService, DraftService>()
        .AddScoped<IPdfService, PdfService>()
        .AddScoped<ILookupService, LookupService>()
        .AddScoped<IAuditLogService, AuditLogService>();
}
