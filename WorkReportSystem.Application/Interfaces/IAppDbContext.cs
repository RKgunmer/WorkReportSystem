using System.Data;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Storage;
using WorkReportSystem.Domain.Entities;

namespace WorkReportSystem.Application.Interfaces;

public interface IAppDbContext
{
    DbSet<User> Users { get; }
    DbSet<WorkTypeMaster> WorkTypes { get; }
    DbSet<PrefectureMaster> Prefectures { get; }
    DbSet<ReportSequence> ReportSequences { get; }
    DbSet<WorkCase> WorkCases { get; }
    DbSet<Report> Reports { get; }
    DbSet<ReportWorkType> ReportWorkTypes { get; }
    DbSet<AuditLog> AuditLogs { get; }
    DbSet<Photo> Photos { get; }
    DbSet<Knowledge> Knowledge { get; }
    DbSet<KnowledgeSource> KnowledgeSources { get; }
    DbSet<KnowledgeExtraction> KnowledgeExtractions { get; }

    Task<int> SaveChangesAsync(CancellationToken cancellationToken = default);

    /// <summary>本登録など、複数テーブルを一括コミットする処理で使用する。</summary>
    Task<IDbContextTransaction> BeginTransactionAsync(CancellationToken cancellationToken = default);

    /// <summary>コミットまで読み取った行を保護したい場合に、分離レベルを指定する。</summary>
    Task<IDbContextTransaction> BeginTransactionAsync(IsolationLevel isolationLevel, CancellationToken cancellationToken = default);

    // 以下の 4 つはトランザクション内で呼び出す。ロックはコミットまで保持する。
    // 取得順は「親案件 → 子報告書 → 採番 (CASE → R)」とする。

    /// <summary>親案件を排他ロックして読む。論理削除済みも返す。</summary>
    Task<WorkCase?> LockWorkCaseAsync(Guid caseId, CancellationToken cancellationToken = default);

    /// <summary>子報告書を更新ロックして読む。論理削除済みも返す。</summary>
    Task<Report?> LockReportAsync(Guid reportId, CancellationToken cancellationToken = default);

    /// <summary>利用者を更新ロックして読む。複数の利用者は UserId の順に取得する。</summary>
    Task<User?> LockUserAsync(Guid userId, CancellationToken cancellationToken = default);

    /// <summary>採番キーの行をロックして次の番号を返す。行がなければ 1 で作成する。</summary>
    Task<int> NextSequenceNumberAsync(string sequenceKey, CancellationToken cancellationToken = default);

    /// <summary>
    /// 読み取り専用の処理を実行し、デッドロックの犠牲になった場合だけやり直す。
    /// 更新を含む処理やトランザクション内では使わない。
    /// </summary>
    Task<T> ReadWithDeadlockRetryAsync<T>(Func<Task<T>> read, CancellationToken cancellationToken = default);

    /// <summary>クライアントが取得時に受け取った rowversion を照合条件にする。</summary>
    void SetExpectedRowVersion<TEntity>(TEntity entity, byte[] expectedRowVersion) where TEntity : class;
}
