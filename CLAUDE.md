あなたはASP.NET CoreとSQL Serverに精通したシニアバックエンドエンジニアです。
添付する設計資料を唯一の仕様根拠として、作業報告書管理システムのMVPバックエンド骨格をC#で生成してください。

【技術構成】
- バックエンド: ASP.NET Core Web API (.NET 10 LTS)
- 言語: C#
- ORM: Entity Framework Core 10
- DB: SQL Server 2025 Express（既存DDL v4を正とする。追加差分 `DDLv4.1.void-reason.sql` あり）
- 認証: Microsoft Entra ID（JWT Bearer）
- フロントエンド: React（今回は対象外）

【参照資料】
1. テーブル定義書v8
2. API一覧v4
3. SQL Server DDL v4

資料間で不一致がある場合は、確定済み業務仕様を優先し、勝手に仕様変更せず「設計資料との不一致一覧」に報告してください。

【フォルダ構成・アーキテクチャ方針】
独自Repository層は作成せず、Application層のServiceから IAppDbContext（Infrastructure層の AppDbContext が実装）を直接利用してください。
IAppDbContextはDbSet相当のエンティティアクセス、SaveChangesAsync等の必要最小限の操作を公開し、独自の汎用CRUD抽象化は作成しない。

WorkReportSystem/
├── WorkReportSystem.Api/
│   ├── Controllers/
│   ├── DTOs/
│   ├── Middleware/
│   └── Program.cs
├── WorkReportSystem.Application/
│   ├── Interfaces/        # IAppDbContext および Service インターフェース
│   ├── Services/
│   └── Validators/
├── WorkReportSystem.Infrastructure/
│   ├── Persistence/
│   │   ├── AppDbContext.cs
│   │   └── Configurations/
│   └── Authentication/
└── WorkReportSystem.Domain/
    └── Entities/

【実装範囲（Phase 1 骨格中心／Phase 2 責務配置）】
1. .NET 10 LTS ソリューション・プロジェクト構成とDI設定
2. DDL v4に合わせたEF Core 10エンティティとFluent API構成
3. IAppDbContext（Application）と AppDbContext（Infrastructure）の実装
4. SQL Server接続設定（設定ファイルまたは環境変数のみ）
5. Microsoft Entra ID JWT Bearer認証設定
6. Controller / Minimal API 構成、DTO、バリデーション配置
7. Serviceインターフェースと骨格実装（未実装処理は明示）
8. 共通例外処理（楽観ロック競合はHTTP 409にマッピング）
9. OpenAPI / Swagger
10. ヘルスチェック

【実装時の追加ルール】
- .NET 10 LTS / EF Core 10 を使用する
- 独自Repository層は作成しない
- Application層に IAppDbContext を定義し、Infrastructure層の AppDbContext が実装する
- 全FKは ON DELETE CASCADE を使用しない
- EF Coreの DeleteBehavior は NoAction を基本とし、既存DDL v4のFK動作に合わせる
- RowVersion は byte[] で定義し、IsRowVersion() による同時実行トークンとして設定する
- AuditLogs はMVP対象としてエンティティとDbContextに含める
- Photos、Knowledge、KnowledgeSources、KnowledgeExtractions はエンティティ定義（および必要に応じたFluent API構成）のみ用意し、MVP用APIは作成しない
- Development環境でもEntra ID JWT Bearer認証を使用する
- TenantId、ClientId などの認証設定が不足する場合は明確な設定エラーを出す
- 認証バイパスは実装しない
- 既存DDL v4とEF Coreモデルの差分を確認し、不一致を勝手に修正しない

【重要な業務仕様】
- WorkCases と Reports は1対多（客先情報は親のみ保持、IsVoidedは使わず Status='Voided'）
- 下書きでは業務入力項目のNULLを許可し、本登録時の必須チェックはAPI側で実施
- 親案件と子報告書の番号は本登録時に採番（親は最初の子報告書の本登録時に自動本登録）
- 親案件の編集は作成者＋管理者
- 他者が作成した登録済み案件への報告書追加は許可
- 子報告書の本登録後訂正は作成者＋管理者
- 報告書の無効化は管理者のみ
- rowversionによる楽観ロックを使用（競合時はHTTP 409、自動上書き禁止）
- AuditLogs で重要操作を監査
- datetime2(3) はUTC保存・JST表示、date型は変換なし
- SQL Serverへの直接業務更新は禁止

【DB実装方針】
- 既存DDL v4を正とする
- DDL v4には追加差分 `DDLv4.1.void-reason.sql`（`Reports.VoidReason`）があり、DDL v4の適用後に適用する
- EF CoreのモデルはDDL v4（追加差分を含む）に一致させる
- EF Coreによる自動スキーマ変更は禁止
- EnsureCreated() を使用しない
- アプリ起動時にMigrationを自動適用しない
- SQL Serverの rowversion を正しくマッピングする

【実装上の制約】
- 仮の業務データを本番コードに埋め込まない
- 未確定事項を勝手に確定しない
- 未実装APIはHTTP 501 Not Implementedを返す。未実装箇所はコード上で明示し、正常終了を装わない。認証・認可は未実装でも省略しない。
- Controllerに業務ロジックを集中させない
- 秘密情報をソースコードに埋め込まない
- 接続文字列は設定ファイルまたは環境変数から取得する
- 全12テーブルについて、カラム名・型・NULL可否・PK・FK・DEFAULT・CHECK・UNIQUE・インデックス・rowversionをDDL v4と照合し、差分を一覧化する。
- Knowledge.ReviewStatusのReturnedや、Reports.ReportVersionのDEFAULT (1)が維持されていることを確認する
- API一覧v4の MVP/管理対象（AUTH-01, CASE-01〜06, REPORT-01〜06, DRAFT-01〜03, PDF-01, LOOKUP-01〜02, AUDIT-01）を骨格対象とし、KNOW-01〜KSRC-03およびPDF-02は今回対象外（未作成または501明示）とする
- バリデーションエラーはAPI一覧v4に合わせてHTTP 422（またはProblemDetails方針を不一致一覧に明記）、楽観ロック競合はHTTP 409とする
- WorkCasesにRegisteredAt列は存在しないため、編集禁止項目チェックでもDTO/Entityに新規追加しない
- Status='Voided'の報告書に対する訂正は拒否する（未確定仕様として明記）
- 楽観ロック更新で影響0件の場合は 404 / 403 / 409 / 状態エラーを区別する

【成果物】
1. ソリューション一式
2. README.md
3. appsettings.Development.json のサンプル（プレースホルダのみ、秘密情報なし）
4. APIエンドポイント一覧
5. 未実装機能一覧
6. 設計資料との不一致一覧
7. dotnet build 結果

【作業手順】
1. 設計資料を読み、テーブル・API・権限の対応を整理する
2. 実装計画を提示する
3. バックエンド骨格を生成し、dotnet build を実行する（エラーがあれば修正）
4. 生成したファイル構成、未実装箇所、DDLとの差分・不一致を報告する

## 認証プロバイダ切替（追記・改訂）
- 既定は Microsoft Entra ID（JWT Bearer）とする（`Auth:Provider = "EntraId"`）。
- GitHub公開・ローカル開発向けに `LocalJwt` への切替をサポートする（`Auth:Provider = "LocalJwt"`）。
- `LocalJwt` は `Development` 環境限定とし、`Staging` / `Production` / 環境未指定など `Development` 以外で有効化されている場合は起動時に失敗（Fail-Fast）させる。
- 認証バイパスは実装しない。`LocalJwt` の署名鍵はファイルへ保存せず環境変数で渡し、実在テナントID・秘密鍵・個人情報はリポジトリに含めない。
- `UserSyncMiddleware` と `CurrentUser` の契約は維持し、Entra ID へ戻す際は `Auth:Provider=EntraId` とテナント設定のみで復帰できるようにする。

## 作業区分の「その他」コードと開発シード（追記）
- 開発・検証用シード（`seed.worktypes.dev.sql`）の仮コード（`DEV_OTHER` 等）は正式確定前の扱いとし、本番適用前に確定コードへ差し替える。
- 「その他」対象コードは `OtherWorkTypeCodes` 構成から参照し、対象区分選択時は `ReportWorkTypes.OtherText`（空白のみ不可）を必須とする。
- 無効化済みの作業区分が既存データに付いている場合の維持・本登録可否などの暫定判断は `docs/discrepancies.md` に記録する。

## 公開範囲・運用メモ（追記）
- 秘密情報・実データ・一時DBはコミット対象外とする。
- 設計資料（xlsx 等）やリポジトリ外ファイルへの参照前提（相対パス）は公開構成に合わせて整理する。