using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Infrastructure.Authentication;
using WorkReportSystem.Infrastructure.Pdf;
using WorkReportSystem.Infrastructure.Persistence;

namespace WorkReportSystem.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services, IConfiguration configuration, IHostEnvironment environment)
    {
        var connectionString = configuration.GetConnectionString("WorkReportDb");
        if (string.IsNullOrWhiteSpace(connectionString) || connectionString.Contains('<'))
            throw new InvalidOperationException(
                "接続設定エラー: ConnectionStrings:WorkReportDb が未設定です（環境変数 ConnectionStrings__WorkReportDb）。");

        services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connectionString));
        services.AddScoped<IAppDbContext>(sp => sp.GetRequiredService<AppDbContext>());

        services.AddHttpContextAccessor();
        services.AddScoped<ICurrentUser, CurrentUser>();
        services.AddWorkReportAuthentication(configuration, environment);

        services.Configure<PdfOptions>(configuration.GetSection(PdfOptions.Section));
        services.AddSingleton<IReportPdfRenderer, QuestPdfReportRenderer>();
        // コンテナーに依存せず同じ帳票になるように、サーバーのシステムフォントを使う。
        QuestPDF.Settings.UseSystemFonts = true;
        // 利用者が入力した特殊な文字 1 つで、出力全体が失敗しないようにする（フォントがない場合は失敗する）。
        QuestPDF.Settings.ThrowOnMissingTextGlyphs = false;
        return services;
    }
}
