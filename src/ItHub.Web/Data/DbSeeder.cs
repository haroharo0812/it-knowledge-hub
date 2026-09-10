using ItHub.Web.Models;
using ItHub.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace ItHub.Web.Data;

/// <summary>初回起動時のスキーマ適用と初期データ投入。</summary>
public static class DbSeeder
{
    public static async Task InitializeAsync(IServiceProvider sp, IConfiguration config)
    {
        var db = sp.GetRequiredService<AppDbContext>();
        await db.Database.MigrateAsync();

        var admin = await SeedRolesAndUsersAsync(sp, config);
        await SeedSettingsAsync(db);
        await SeedTaxonomyAsync(db);
        await SeedArticlesAsync(db, admin);
        await SeedOfferingsAsync(db);
        await SeedWorksAndSkillsAsync(db);
        await SeedTicketsAsync(sp, db, admin);
    }

    /// <summary>ロールと初期ユーザーを用意し、管理者を返す。</summary>
    private static async Task<AppUser> SeedRolesAndUsersAsync(IServiceProvider sp, IConfiguration config)
    {
        var roleManager = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var role in Roles.All)
            if (!await roleManager.RoleExistsAsync(role))
                await roleManager.CreateAsync(new IdentityRole(role));

        var userManager = sp.GetRequiredService<UserManager<AppUser>>();

        var admin = await EnsureUserAsync(userManager,
            config["Seed:AdminEmail"] ?? "admin@localhost",
            config["Seed:AdminPassword"] ?? "Admin#2026",
            config["Seed:AdminDisplayName"] ?? "サイト管理者",
            Roles.Admin);

        await EnsureUserAsync(userManager,
            config["Seed:MemberEmail"] ?? "member@localhost",
            config["Seed:MemberPassword"] ?? "Member#2026",
            config["Seed:MemberDisplayName"] ?? "テストメンバー",
            Roles.Member);

        return admin;
    }

    private static async Task<AppUser> EnsureUserAsync(UserManager<AppUser> um, string email, string password,
        string displayName, string role)
    {
        var user = await um.FindByEmailAsync(email);
        if (user is not null)
        {
            if (!await um.IsInRoleAsync(user, role)) await um.AddToRoleAsync(user, role);
            return user;
        }

        user = new AppUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            DisplayName = displayName,
        };
        var result = await um.CreateAsync(user, password);
        if (!result.Succeeded)
            throw new InvalidOperationException(
                $"初期ユーザー {email} の作成に失敗しました: {string.Join(" / ", result.Errors.Select(e => e.Description))}");
        await um.AddToRoleAsync(user, role);
        return user;
    }

    private static async Task SeedSettingsAsync(AppDbContext db)
    {
        if (await db.SiteSettings.AnyAsync()) return;

        db.SiteSettings.AddRange(
            New(SiteSettingsService.SiteName, "IT Knowledge Hub", "サイト名(ヘッダーとタイトルに出ます)"),
            New(SiteSettingsService.Tagline, "情報共有と、お仕事のご相談窓口", "サイト名の下に出る短い説明"),
            New(SiteSettingsService.HeroTitle, "IT の「調べた・作った・つまずいた」を、共有して仕事にする。",
                "トップページ最上部の見出し"),
            New(SiteSettingsService.HeroLead,
                "情報システム部門の現場で扱ってきた Microsoft 365 / Power Platform / 業務システム開発の知見を公開しています。"
                + "検証や設計、資料づくりのご相談は、チケットを発行してお送りください。",
                "トップページ最上部のリード文"),
            New(SiteSettingsService.OwnerName, "サイト運営者", "運営者名"),
            New(SiteSettingsService.OwnerRole, "IT インフラ / 情報システム・導入推進", "肩書き"),
            New(SiteSettingsService.OwnerBio,
                "工事原価管理システムのサポート統括を経て、現在は情報システム部門で Microsoft 365 と Power Platform の"
                + "導入推進を担当しています。調査・検証・手順化・利用者向けの資料づくりまでを一人称で回すのが得意分野です。",
                "プロフィール本文"),
            New(SiteSettingsService.ContactEmail, "contact@example.local", "問い合わせ先メールアドレス"),
            New(SiteSettingsService.ResponseNote, "平日 2 営業日以内に一次回答をお送りします。", "返信目安の表示文言"),
            New(SiteSettingsService.FooterNote, "本サイトは検証用のローカル環境で動作しています。", "フッターの注記")
        );
        await db.SaveChangesAsync();

        static SiteSetting New(string k, string v, string d) => new() { Key = k, Value = v, Description = d };
    }

    private static async Task SeedTaxonomyAsync(AppDbContext db)
    {
        if (await db.Categories.AnyAsync()) return;

        db.Categories.AddRange(
            new Category { Name = "Microsoft 365", Slug = "m365", ColorHex = "#4F8CFF", SortOrder = 1,
                Description = "Copilot / Purview / Entra ID など、テナント運用まわりの調査メモ。" },
            new Category { Name = "Power Platform", Slug = "power-platform", ColorHex = "#8B5CF6", SortOrder = 2,
                Description = "Power Apps / Automate / Copilot Studio のライセンス境界と実装パターン。" },
            new Category { Name = "アプリ開発", Slug = "development", ColorHex = "#22C55E", SortOrder = 3,
                Description = "ASP.NET Core / C# / SQL Server で業務システムを組むときの実装知見。" },
            new Category { Name = "インフラ / ネットワーク", Slug = "infra", ColorHex = "#F59E0B", SortOrder = 4,
                Description = "オンプレとクラウドの構成、IaaS 移行、監視とバックアップ。" },
            new Category { Name = "情報システム運用", Slug = "operations", ColorHex = "#EC4899", SortOrder = 5,
                Description = "ヘルプデスク、資産管理、社内展開の進め方。" }
        );

        db.Tags.AddRange(
            new Tag { Name = "Copilot", Slug = "copilot" },
            new Tag { Name = "ライセンス", Slug = "license" },
            new Tag { Name = "ASP.NET Core", Slug = "aspnetcore" },
            new Tag { Name = "SQL Server", Slug = "sqlserver" },
            new Tag { Name = "EF Core", Slug = "efcore" },
            new Tag { Name = "セキュリティ", Slug = "security" },
            new Tag { Name = "Azure", Slug = "azure" },
            new Tag { Name = "運用設計", Slug = "operation-design" },
            new Tag { Name = "PowerShell", Slug = "powershell" },
            new Tag { Name = "検証メモ", Slug = "verification" }
        );
        await db.SaveChangesAsync();
    }

    private static async Task SeedArticlesAsync(AppDbContext db, AppUser admin)
    {
        if (await db.Articles.AnyAsync()) return;

        var cats = await db.Categories.ToDictionaryAsync(c => c.Slug, c => c.Id);
        var tags = await db.Tags.ToDictionaryAsync(t => t.Slug, t => t.Id);
        var now = DateTime.UtcNow;

        void Add(string title, string slug, string summary, string body, string cat, string[] tagSlugs,
            Visibility vis, ContentStatus status, int daysAgo, bool pinned = false)
        {
            db.Articles.Add(new Article
            {
                Title = title,
                Slug = slug,
                Summary = summary,
                Body = body,
                CategoryId = cats.TryGetValue(cat, out var cid) ? cid : null,
                AuthorId = admin.Id,
                Visibility = vis,
                Status = status,
                IsPinned = pinned,
                ShareToken = TokenGenerator.NewShareToken(),
                CreatedAt = now.AddDays(-daysAgo),
                UpdatedAt = now.AddDays(-daysAgo),
                PublishedAt = status == ContentStatus.Published ? now.AddDays(-daysAgo) : null,
                ViewCount = Random.Shared.Next(12, 480),
                ArticleTags = [.. tagSlugs.Where(tags.ContainsKey).Select(s => new ArticleTag { TagId = tags[s] })],
            });
        }

        Add("公開範囲を 4 段階で持つ設計にした理由", "visibility-four-levels",
            "「公開」と「非公開」の 2 値では、実務で必ず足りなくなります。リンク限定と登録者限定を足した 4 段階にした経緯と、実装上の分岐の置き方をまとめました。",
            """
            社内向けの情報共有基盤を作るとき、最初は `IsPublic` という bool 一つで始めがちです。
            しかし運用が始まると、だいたい次の要求が出てきます。

            - 「この手順書は URL を送った相手だけに見せたい」
            - 「登録してくれた人にだけ、詳細版を出したい」
            - 「下書きは自分だけ見たい」

            ## 4 段階の定義

            | 値 | 名称 | 見える人 | 一覧・検索 |
            | --- | --- | --- | --- |
            | Public | 公開 | 全員 | 載る |
            | Unlisted | リンク限定 | 共有 URL を知る人 | 載らない |
            | Members | 登録者限定 | ログイン済み利用者 | 載る(本文は要ログイン) |
            | Private | 非公開 | 管理者のみ | 載らない |

            ## 実装で気をつけたこと

            判定を 1 か所にまとめること。ビューやコントローラーに `if` を散らすと、
            後から 1 か所だけ直し忘れて情報が漏れます。このサイトでは `VisibilityPolicy` に
            **一覧用のクエリ絞り込み**と**単体の閲覧可否**の 2 つだけを置いています。

            ```csharp
            public static IQueryable<Article> ListVisibleTo(this IQueryable<Article> q, ViewerContext v)
            {
                if (v.IsAdmin) return q;
                if (v.IsMember)
                    return q.Where(a => a.Status == ContentStatus.Published
                        && (a.Visibility == Visibility.Public || a.Visibility == Visibility.Members));
                return q.Where(a => a.Status == ContentStatus.Published && a.Visibility == Visibility.Public);
            }
            ```

            公開状態(下書き / 公開中 / アーカイブ)と公開範囲を**別の軸**にしたのもポイントです。
            「公開範囲は Public だが、まだ下書き」という状態を素直に表現できます。
            """,
            "development", ["aspnetcore", "security", "operation-design"], Visibility.Public, ContentStatus.Published, 2, pinned: true);

        Add("チケット番号の採番で二重発行を起こさない", "ticket-number-sequence",
            "月ごとに 1 から振り直す受付番号を、同時アクセスでも重複させないための実装。EF Core の明示トランザクションと直列化レベルの使い分けです。",
            """
            受付番号は `REQ-202609-0001` の形式で、月ごとに採番し直しています。
            `COUNT(*) + 1` で作ると、同時に 2 件届いたときに同じ番号が出ます。

            ## カウンタ表を直列化して更新する

            ```csharp
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable, ct);
            var seq = await db.TicketSequences.FirstOrDefaultAsync(s => s.YearMonth == ym, ct);
            seq ??= db.TicketSequences.Add(new TicketSequence { YearMonth = ym }).Entity;
            seq.LastNumber++;
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
            ```

            ## 落とし穴: 接続の自動リトライと明示トランザクション

            `EnableRetryOnFailure()` を有効にしたまま `BeginTransaction` を使うと、
            実行時に `The configured execution strategy does not support user-initiated transactions`
            で落ちます。リトライを使うなら `CreateExecutionStrategy().ExecuteAsync(...)` で
            トランザクション全体を包み直す必要があります。

            このサイトは単一ノード想定なので、リトライを付けずに素直な明示トランザクションにしました。
            """,
            "development", ["efcore", "sqlserver", "aspnetcore"], Visibility.Public, ContentStatus.Published, 5);

        Add("SQL Server をアプリ専用インスタンスで立てる", "dedicated-sql-instance",
            "既存インスタンスに相乗りせず、案件ごとに専用インスタンスを作る運用の手順とメリット。LocalDB と Express の使い分けも整理しました。",
            """
            検証環境で既存の `.\SQLEXPRESS` に相乗りすると、他案件の DB とバックアップやログが混ざります。
            案件ごとにインスタンスを分けると、丸ごと止める・消すが安全にできます。

            ## LocalDB で専用インスタンスを作る

            ```powershell
            sqllocaldb create ItHub -s      # 作成して起動
            sqllocaldb info ItHub           # 状態確認
            sqllocaldb stop ItHub           # 停止
            sqllocaldb delete ItHub         # 破棄
            ```

            接続文字列は `Server=(localdb)\ItHub;Database=ItHubDb;Trusted_Connection=True` です。

            ## IaaS へ載せ替えるとき

            LocalDB は開発用でサービスとして常駐しません。サーバーに載せる段階では
            SQL Server Express / Standard の名前付きインスタンスに切り替えます。
            アプリ側は接続文字列 1 行の差し替えで済むよう、DB 固有機能を避けて組んでおくのが安全です。
            """,
            "infra", ["sqlserver", "azure", "verification"], Visibility.Public, ContentStatus.Published, 9);

        Add("IaaS 公開前のチェックリスト(自分用)", "iaas-publish-checklist",
            "自分で運用する Web サイトを VM に載せる前に、毎回確認している項目。HTTPS、バックアップ、ログ、更新、権限の 5 分類。",
            """
            公開してから慌てないための、自分用のチェックリストです。**リンク限定**にしてあります。

            ## 1. 通信

            - [ ] 独自ドメインの A レコードを VM のパブリック IP に向けた
            - [ ] 証明書を取得し、自動更新を仕込んだ
            - [ ] HTTP は HTTPS へリダイレクトする
            - [ ] ネットワークセキュリティグループで 80/443 以外を閉じた

            ## 2. データ

            - [ ] DB の完全バックアップを日次で取得している
            - [ ] 復元手順を実際に一度試した
            - [ ] 添付ファイルの保存先もバックアップ対象に入っている

            ## 3. ログと監視

            - [ ] アプリのログをファイルに残し、ローテーションしている
            - [ ] 死活監視を外部から掛けている

            ## 4. 更新

            - [ ] OS とランタイムの更新方針を決めた
            - [ ] 配置は無停止でなくてよいか、関係者と合意した

            ## 5. 権限

            - [ ] 管理者アカウントの初期パスワードを変更した
            - [ ] 管理画面への到達経路を絞った(IP 制限や別ポート)
            """,
            "infra", ["azure", "security", "operation-design"], Visibility.Unlisted, ContentStatus.Published, 12);

        Add("Copilot 展開でつまずいた点と、先に決めておくとよいこと", "copilot-rollout-lessons",
            "1,000 名規模の導入推進で実際に効いた順番と、後から手戻りした判断。登録者限定で詳細を公開しています。",
            """
            登録メンバー向けに、実際の進め方を具体的に書いています。

            ## 先に決めておくと手戻りが減るもの

            1. **どの部門から始めるか**より先に、**何をもって成功とするか**
            2. 利用ログをどこまで見るか(取得可否ではなく、見る運用があるか)
            3. 禁止事項の書き方 — 「やってはいけないこと」だけの通達は読まれない

            ## 効果があった打ち手

            - 業務で実際に使っている資料を教材にした短い勉強会
            - 「試して失敗しても構わない場所」を明示的に用意した
            - 質問窓口を 1 本にまとめ、回答をそのままナレッジ化した

            ## うまくいかなかった打ち手

            - 網羅的なマニュアルの配布(読まれない)
            - 利用率だけを追う指標設定(数字合わせの利用が増える)
            """,
            "m365", ["copilot", "operation-design"], Visibility.Members, ContentStatus.Published, 16);

        Add("Power Platform のライセンス境界メモ", "power-platform-license-boundary",
            "追加費用が発生する境界だけを、判断に使える粒度で整理したもの。仕様変更が多い領域のため、確認日を明記しています。",
            """
            公式ドキュメントの記載が変わりやすい領域です。**確認日を必ず添えて**社内共有しています。

            ## 費用が変わる主な分岐

            - コネクタが標準か Premium か
            - Dataverse を使うか、SharePoint リストで済ませるか
            - フローのトリガーが何か(利用者操作か、自動実行か)

            ## 運用でやっていること

            四半期に一度、公式ドキュメントの該当ページを見直して差分だけを追記します。
            全文を書き直すと、どこが変わったのか分からなくなるためです。
            """,
            "power-platform", ["license", "operation-design"], Visibility.Members, ContentStatus.Published, 21);

        Add("ヘルプデスク問い合わせの分類を作り直した", "helpdesk-taxonomy-redesign",
            "書きかけ。件数の多い順ではなく、対処の型が同じものでまとめ直す方針を検討中です。",
            """
            分類が 40 個あって、誰も正しく選べていませんでした。

            件数順ではなく「対処の型」でまとめると 8 分類になりそうです。まだ検討中。
            """,
            "operations", ["operation-design"], Visibility.Private, ContentStatus.Draft, 1);

        Add("PowerShell で作る配布用の点検ツール", "powershell-diagnostic-tool",
            "利用者に配って自分で実行してもらう診断スクリプトの作り方。GUI を付けると回収率が上がります。",
            """
            ヘルプデスクの一次切り分けを、利用者自身にやってもらうためのツールです。

            ## 設計方針

            - **1 ファイルで完結**させる(zip を解凍させない)
            - 実行結果はテキストで保存し、そのまま貼り付けてもらう
            - 管理者権限が要る処理は入れない

            ## GUI を付ける

            Windows PowerShell 5.1 なら追加インストールなしで Windows Forms が使えます。
            ボタン 1 つの画面を付けるだけで、「実行方法が分からない」という問い合わせが目に見えて減りました。

            ```powershell
            Add-Type -AssemblyName System.Windows.Forms
            $form = New-Object System.Windows.Forms.Form
            $form.Text = "PC 点検ツール"
            ```
            """,
            "operations", ["powershell", "verification"], Visibility.Public, ContentStatus.Published, 28);

        Add("EF Core の GroupBy でハマった変換エラー", "efcore-groupby-pitfall",
            "集計結果を record のコンストラクタで受けると翻訳できません。回避のためのプロジェクションの書き方。",
            """
            次のように書くと、実行時に翻訳できず例外になります。

            ```csharp
            // NG: record のコンストラクタ呼び出しは SQL に変換できない
            var stats = await db.Tickets
                .GroupBy(t => t.Status)
                .Select(g => new StatusStat(g.Key, g.Count()))
                .ToListAsync();
            ```

            匿名型でいったん受けて、メモリ上で詰め替えます。

            ```csharp
            var raw = await db.Tickets
                .GroupBy(t => t.Status)
                .Select(g => new { g.Key, Count = g.Count() })
                .ToListAsync();
            var stats = raw.Select(x => new StatusStat(x.Key, x.Count)).ToList();
            ```
            """,
            "development", ["efcore", "sqlserver"], Visibility.Public, ContentStatus.Published, 34);

        Add("社内展開の資料は「1 枚」から作る", "one-page-first",
            "詳細な手順書より先に、A4 1 枚を作る。読み手が受け取れる分量から逆算する資料づくりの順序。",
            """
            手順書を 40 ページ書いてから 1 枚にまとめるのではなく、**1 枚を先に作ります**。

            1 枚に収まらないなら、それは伝えたいことが絞れていない証拠でした。
            1 枚を関係者に見せて反応を確認してから、詳細を足していくと手戻りがほとんど出ません。
            """,
            "operations", ["operation-design"], Visibility.Public, ContentStatus.Published, 41);

        await db.SaveChangesAsync();

        // SaveChanges が UpdatedAt を現在時刻で上書きするため、初期データは作成日時に揃え直す
        await db.Articles.ExecuteUpdateAsync(s => s.SetProperty(a => a.UpdatedAt, a => a.CreatedAt));
    }

    private static async Task SeedOfferingsAsync(AppDbContext db)
    {
        if (await db.ServiceOfferings.AnyAsync()) return;

        db.ServiceOfferings.AddRange(
            new ServiceOffering
            {
                Title = "技術調査・比較検討レポート",
                Description = "製品選定やライセンス体系の比較を、判断に使える粒度で文書化します。"
                            + "出典 URL と確認日を必ず添え、確定した事実と推測を分けて書きます。",
                PriceNote = "10 万円〜", LeadTimeNote = "2〜3 週間", Icon = "🔎",
                DefaultRequestType = RequestType.Research, SortOrder = 1,
            },
            new ServiceOffering
            {
                Title = "業務システムの設計・開発",
                Description = "ASP.NET Core / C# / SQL Server で、申請・承認・集計まわりの業務システムを構築します。"
                            + "小さく動くものを先に出して、使いながら詰めていく進め方が得意です。",
                PriceNote = "応相談", LeadTimeNote = "1〜3 か月", Icon = "⚙",
                DefaultRequestType = RequestType.Development, SortOrder = 2,
            },
            new ServiceOffering
            {
                Title = "Microsoft 365 / Power Platform 導入推進",
                Description = "テナント設定の棚卸しから、利用者向けの展開設計、社内資料づくりまで。"
                            + "「配って終わり」にしないための導線づくりを一緒に考えます。",
                PriceNote = "月額 応相談", LeadTimeNote = "3 か月〜", Icon = "◈",
                DefaultRequestType = RequestType.Consulting, SortOrder = 3,
            },
            new ServiceOffering
            {
                Title = "社内向け手順書・研修資料の作成",
                Description = "現場が読める分量と言葉に落とした手順書、勉強会用のスライドを作成します。"
                            + "既存資料のリライトのみのご依頼も承ります。",
                PriceNote = "5 万円〜", LeadTimeNote = "1〜2 週間", Icon = "✎",
                DefaultRequestType = RequestType.Training, SortOrder = 4,
            },
            new ServiceOffering
            {
                Title = "スポット相談 / 壁打ち",
                Description = "進め方に迷っている段階のご相談。1 時間から承ります。"
                            + "「何を調べればよいか」を一緒に決めるところからで構いません。",
                PriceNote = "1 時間 1.5 万円", LeadTimeNote = "日程調整のうえ随時", Icon = "◇",
                DefaultRequestType = RequestType.Consulting, SortOrder = 5,
            }
        );
        await db.SaveChangesAsync();
    }

    private static async Task SeedWorksAndSkillsAsync(AppDbContext db)
    {
        if (!await db.WorkItems.AnyAsync())
        {
            db.WorkItems.AddRange(
                new WorkItem
                {
                    Title = "1,000 名規模の Microsoft 365 Copilot 全社導入の推進",
                    ClientLabel = "設備工事業 A 社(上場)", Period = "2025-04 〜 継続中",
                    Summary = "テナント設定の棚卸し、利用規程とガイドラインの整備、経営層向け説明資料、"
                            + "現場向けの 1 枚ルールまでを担当。利用状況の可視化と改善サイクルの設計も行いました。",
                    Technologies = "Microsoft 365, Copilot, Purview, Entra ID",
                    Visibility = Visibility.Public, SortOrder = 1,
                },
                new WorkItem
                {
                    Title = "工事原価管理システムのサポート統括",
                    ClientLabel = "パッケージベンダー", Period = "長期",
                    Summary = "3,000 社の導入企業に対する製品検証・操作説明・導入支援・コンテンツ作成を統括。"
                            + "問い合わせ内容を分類し、ナレッジ化して一次回答の自己解決率を上げる運用を作りました。",
                    Technologies = "業務パッケージ, 会計, サポート運用設計",
                    Visibility = Visibility.Public, SortOrder = 2,
                },
                new WorkItem
                {
                    Title = "基幹システム連携の社内問い合わせ回答エージェント構築",
                    ClientLabel = "設備工事業 A 社", Period = "2026-07 〜 2026-09",
                    Summary = "登録基準に関する定型問い合わせを、選択誘導型のエージェントで自己解決に寄せる仕組みを設計・構築。"
                            + "追加ライセンス費用が発生しない構成に収めています。",
                    Technologies = "Copilot Studio, Power Automate, Adaptive Cards",
                    Visibility = Visibility.Public, SortOrder = 3,
                },
                new WorkItem
                {
                    Title = "販売管理システムの新規構築(社内検証)",
                    ClientLabel = "自社検証", Period = "2026-09",
                    Summary = "ASP.NET Core と EF Core で、商品管理・受注・在庫・管理画面までを構築。"
                            + "自動テストで回帰を担保しています。",
                    Technologies = "ASP.NET Core, EF Core, SQL Server, xUnit",
                    Visibility = Visibility.Members, SortOrder = 4,
                },
                new WorkItem
                {
                    Title = "(下書き)社内ネットワーク更改の構成検討",
                    ClientLabel = "非公開", Period = "検討中",
                    Summary = "公開範囲の動作確認用に置いてある非公開の実績です。管理者だけに見えます。",
                    Technologies = "ネットワーク設計",
                    Visibility = Visibility.Private, SortOrder = 5,
                }
            );
        }

        if (!await db.Skills.AnyAsync())
        {
            db.Skills.AddRange(
                new Skill { Category = "クラウド / SaaS", Name = "Microsoft 365 テナント運用", Level = 5, SortOrder = 1, Note = "Copilot / Purview / Entra ID" },
                new Skill { Category = "クラウド / SaaS", Name = "Power Platform", Level = 4, SortOrder = 2, Note = "Apps / Automate / Copilot Studio" },
                new Skill { Category = "クラウド / SaaS", Name = "Microsoft Azure", Level = 3, SortOrder = 3, Note = "IaaS 中心。構成と費用試算" },
                new Skill { Category = "開発", Name = "C# / ASP.NET Core", Level = 4, SortOrder = 4, Note = "業務システムの設計・実装" },
                new Skill { Category = "開発", Name = "SQL Server / T-SQL", Level = 4, SortOrder = 5, Note = "設計、チューニング、移行" },
                new Skill { Category = "開発", Name = "PowerShell", Level = 4, SortOrder = 6, Note = "運用自動化と配布ツール" },
                new Skill { Category = "業務知識", Name = "会計 / 原価管理", Level = 4, SortOrder = 7, Note = "工事原価、経費精算、仕訳" },
                new Skill { Category = "業務知識", Name = "情報システム運用", Level = 5, SortOrder = 8, Note = "ヘルプデスク、資産管理、社内展開" },
                new Skill { Category = "ドキュメント", Name = "手順書 / 研修資料の作成", Level = 5, SortOrder = 9, Note = "読み手に合わせた分量設計" }
            );
        }

        await db.SaveChangesAsync();
    }

    private static async Task SeedTicketsAsync(IServiceProvider sp, AppDbContext db, AppUser admin)
    {
        if (await db.Tickets.AnyAsync()) return;

        var service = sp.GetRequiredService<TicketService>();

        var samples = new (string Title, string Body, RequestType Type, string Name, string Email,
            string? Company, TicketStatus Target, Visibility Vis, string? PublicSummary, int DaysAgo)[]
        {
            ("Microsoft 365 と他社グループウェアの比較資料を作ってほしい",
             "情シス 3 名の会社です。社内の合意形成に使う比較資料が欲しく、費用と運用負荷の観点で 10 ページ程度にまとめていただきたいです。",
             RequestType.Research, "田中 一郎", "tanaka@example.com", "株式会社サンプル商事",
             TicketStatus.Resolved, Visibility.Public,
             "グループウェア 2 製品の比較資料を作成しました。費用・運用負荷・移行難易度の 3 観点で整理し、社内稟議にそのまま使える形式で納品しています。", 45),

            ("勤怠データの集計を自動化したい",
             "Excel で毎月手作業している集計を自動化したいです。現状のファイルをお見せしながら相談させてください。",
             RequestType.Development, "佐藤 花子", "sato@example.com", "サトウ製作所",
             TicketStatus.InProgress, Visibility.Public,
             "月次の勤怠集計を自動化する仕組みを構築中です。既存の Excel 運用を残したまま段階的に移行する方針で進めています。", 12),

            ("Power Automate の承認フローが途中で止まる",
             "承認依頼は飛ぶのですが、承認後の後続処理が動きません。原因の切り分けをお願いしたいです。",
             RequestType.Consulting, "鈴木 次郎", "suzuki@example.com", null,
             TicketStatus.Waiting, Visibility.Private, null, 6),

            ("社内向けの生成 AI 勉強会をお願いしたい",
             "全社員向けに 60 分程度の勉強会を検討しています。実務でどう使うかを中心にお願いできますか。",
             RequestType.Training, "高橋 美咲", "takahashi@example.com", "タカハシ工業株式会社",
             TicketStatus.Triage, Visibility.Private, null, 3),

            ("見積のご相談(社内ポータル刷新)",
             "SharePoint で作った社内ポータルが使われていません。刷新の概算見積をいただけますか。",
             RequestType.Estimate, "山本 健太", "yamamoto@example.com", "ヤマモトホールディングス",
             TicketStatus.New, Visibility.Private, null, 1),
        };

        foreach (var s in samples)
        {
            var ticket = new Ticket
            {
                Title = s.Title, Body = s.Body, RequestType = s.Type,
                RequesterName = s.Name, RequesterEmail = s.Email, RequesterCompany = s.Company,
            };
            await service.IssueAsync(ticket, "127.0.0.1");

            // 発行日時をサンプルらしく過去にずらす
            ticket.CreatedAt = DateTime.UtcNow.AddDays(-s.DaysAgo);
            ticket.AssigneeId = admin.Id;
            await db.SaveChangesAsync();

            // 目的の状態まで、許可された遷移をたどって進める
            var guard = 0;
            while (ticket.Status != s.Target && guard++ < 6)
            {
                var next = TicketService.AllowedTransitions[ticket.Status]
                    .OrderBy(x => Math.Abs((int)x - (int)s.Target))
                    .First();
                await service.ChangeStatusAsync(ticket, next, "サイト管理者");
            }

            if (s.Vis != Visibility.Private)
                await service.ChangeVisibilityAsync(ticket, s.Vis, s.PublicSummary, "サイト管理者");

            db.TicketComments.Add(new TicketComment
            {
                TicketId = ticket.Id, AuthorName = "サイト管理者", IsStaff = true, IsInternal = false,
                Body = "ご依頼ありがとうございます。内容を確認のうえ、2 営業日以内に一次回答をお送りします。",
                CreatedAt = ticket.CreatedAt.AddHours(3),
            });
            db.TicketComments.Add(new TicketComment
            {
                TicketId = ticket.Id, AuthorName = "サイト管理者", IsStaff = true, IsInternal = true,
                Body = "【社内メモ】依頼者には見えません。工数の目安と確認事項をここに書きます。",
                CreatedAt = ticket.CreatedAt.AddHours(4),
            });
            await db.SaveChangesAsync();
        }
    }
}
