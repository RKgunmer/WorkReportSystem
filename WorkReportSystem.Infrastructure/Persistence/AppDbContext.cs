using System.Data;
using Microsoft.Data.SqlClient;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Conventions;
using Microsoft.EntityFrameworkCore.Storage;
using Microsoft.EntityFrameworkCore.Storage.ValueConversion;
using WorkReportSystem.Application.Interfaces;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Infrastructure.Persistence;

/// <summary>DDL v4 を正とする。Migration と EnsureCreated は使用しない。</summary>
public class AppDbContext(DbContextOptions<AppDbContext> options) : DbContext(options), IAppDbContext
{
    public DbSet<User> Users => Set<User>();
    public DbSet<WorkTypeMaster> WorkTypes => Set<WorkTypeMaster>();
    public DbSet<PrefectureMaster> Prefectures => Set<PrefectureMaster>();
    public DbSet<ReportSequence> ReportSequences => Set<ReportSequence>();
    public DbSet<WorkCase> WorkCases => Set<WorkCase>();
    public DbSet<Report> Reports => Set<Report>();
    public DbSet<ReportWorkType> ReportWorkTypes => Set<ReportWorkType>();
    public DbSet<AuditLog> AuditLogs => Set<AuditLog>();
    public DbSet<Photo> Photos => Set<Photo>();
    public DbSet<Knowledge> Knowledge => Set<Knowledge>();
    public DbSet<KnowledgeSource> KnowledgeSources => Set<KnowledgeSource>();
    public DbSet<KnowledgeExtraction> KnowledgeExtractions => Set<KnowledgeExtraction>();

    public Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default) =>
        Database.BeginTransactionAsync(cancellationToken);

    public Task<IDbContextTransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default) =>
        Database.BeginTransactionAsync(isolationLevel, cancellationToken);

    public async Task<WorkCase?> LockWorkCaseAsync(Guid caseId, CancellationToken cancellationToken = default)
    {
        EnsureInTransaction();
        // 後で親を更新するため、最初から排他ロックにする（格上げによるデッドロックを防ぐ）。
        var rows = await WorkCases.FromSqlInterpolated(
            $"SELECT * FROM dbo.WorkCases WITH (XLOCK, ROWLOCK, HOLDLOCK) WHERE CaseId = {caseId}")
            .ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }

    public async Task<Report?> LockReportAsync(Guid reportId, CancellationToken cancellationToken = default)
    {
        EnsureInTransaction();
        var rows = await Reports.FromSqlInterpolated(
            $"SELECT * FROM dbo.Reports WITH (UPDLOCK, ROWLOCK, HOLDLOCK) WHERE ReportId = {reportId}")
            .ToListAsync(cancellationToken);
        return rows.SingleOrDefault();
    }

    public async Task<int> NextSequenceNumberAsync(string sequenceKey, CancellationToken cancellationToken = default)
    {
        EnsureInTransaction();
        // SERIALIZABLE により、行がない場合もキー範囲をロックして同時の初期化を直列化する。
        const string sql = """
            SET NOCOUNT ON;
            DECLARE @next int;
            UPDATE dbo.ReportSequences WITH (UPDLOCK, SERIALIZABLE)
               SET @next = LastNumber = LastNumber + 1
             WHERE SequenceKey = @key;
            IF @@ROWCOUNT = 0
            BEGIN
                SET @next = 1;
                INSERT INTO dbo.ReportSequences (SequenceKey, LastNumber) VALUES (@key, @next);
            END;
            SELECT @next AS [Value];
            """;
        var key = new SqlParameter("@key", SqlDbType.VarChar, 20) { Value = sequenceKey };
        var rows = await Database.SqlQueryRaw<int>(sql, key).ToListAsync(cancellationToken);
        return rows.Single();
    }

    private void EnsureInTransaction()
    {
        if (Database.CurrentTransaction is null)
            throw new InvalidOperationException("ロックを伴う操作はトランザクション内で実行してください。");
    }

    public void SetExpectedRowVersion<TEntity>(TEntity entity, byte[] expectedRowVersion) where TEntity : class =>
        Entry(entity).Property("RowVersion").OriginalValue = expectedRowVersion;

    protected override void ConfigureConventions(ModelConfigurationBuilder configurationBuilder)
    {
        // DDL にないインデックスがモデルに追加されないようにする。
        configurationBuilder.Conventions.Remove(typeof(ForeignKeyIndexConvention));
        configurationBuilder.Properties<DateTime>().HaveColumnType("datetime2(3)").HaveConversion<UtcDateTimeConverter>();
    }

    protected override void OnModelCreating(ModelBuilder modelBuilder) =>
        modelBuilder.ApplyConfigurationsFromAssembly(typeof(AppDbContext).Assembly);

    private sealed class UtcDateTimeConverter() : ValueConverter<DateTime, DateTime>(
        v => v.Kind == DateTimeKind.Local ? v.ToUniversalTime() : v,
        v => DateTime.SpecifyKind(v, DateTimeKind.Utc));
}
