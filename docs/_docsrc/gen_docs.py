# it-knowledge-hub の機能説明書・システム仕様書 JSON を組み立てる
import json, os, re

P = r"C:\Users\HideoA\Desktop\Calude\it-knowledge-hub"
W = os.path.join(P, "src", "ItHub.Web")
OUT = os.path.join(P, "docs", "_docsrc")
I = "img/"

# ---------- スキーマ(マイグレーション InitialCreate) ----------
mig = open(os.path.join(W, "Data", "Migrations", "20260909234730_InitialCreate.cs"), encoding="utf-8-sig").read()
up = mig.split("protected override void Down", 1)[0]
tables, order = {}, []
for m in re.finditer(r'migrationBuilder\.CreateTable\(\s*name: "(\w+)",\s*columns: table => new\s*\{(.*?)\},\s*constraints: table =>\s*\{(.*?)\n                \}\);', up, re.S):
    name, cols_src, cons = m.groups()
    cols = []
    for c in re.finditer(r'(\w+) = table\.Column<([\w?]+)>\(type: "([^"]+)"(?:, maxLength: \d+)?, nullable: (true|false)\)(\s*\.Annotation\("SqlServer:Identity"[^)]*\))?', cols_src):
        cols.append([c.group(1), c.group(3) + (" IDENTITY" if c.group(5) else ""), "可" if c.group(4) == "true" else "不可", ""])
    pk = re.search(r'PrimaryKey\("\w+", x => (?:x\.(\w+)|new \{ (.*?) \})\)', cons)
    keys = [pk.group(1)] if pk.group(1) else re.findall(r"x\.(\w+)", pk.group(2))
    for col in cols:
        if col[0] in keys: col[3] = "PK"; col[2] = "不可"
    fks = []
    for f in re.finditer(r'ForeignKey\(\s*name: "(\w+)",\s*column: x => x\.(\w+),\s*principalTable: "(\w+)",\s*principalColumn: "(\w+)"(?:,\s*onDelete: ReferentialAction\.(\w+))?\)', cons):
        fks.append((f.group(1), f.group(2), f.group(3), f.group(5) or "NoAction"))
        for col in cols:
            if col[0] == f.group(2): col[3] = (col[3] + f" FK→{f.group(3)}({f.group(5) or 'NoAction'})").strip()
    tables[name] = {"cols": cols, "fks": fks, "ix": []}
    order.append(name)
for m in re.finditer(r'migrationBuilder\.CreateIndex\(\s*name: "(\w+)",\s*table: "(\w+)",\s*(?:column: "(\w+)"|columns: new\[\] \{ (.*?) \})(.*?)\);', up, re.S):
    ix, t, c1, cs, rest = m.groups()
    cols = [c1] if c1 else re.findall(r'"(\w+)"', cs)
    uq = "unique: true" in rest
    flt = re.search(r'filter: "([^"]+)"', rest)
    tables[t]["ix"].append(("一意索引" if uq else "索引", ix, ", ".join(cols) + (f"(条件 {flt.group(1)})" if flt else "")))
    if uq and len(cols) == 1:
        for col in tables[t]["cols"]:
            if col[0] == cols[0] and "一意" not in col[3]: col[3] = (col[3] + " 一意").strip()
assert len(tables) == 21, len(tables)

# 列の説明: モデルの XML コメント + 設計書 + Identity 標準
desc = {}
ctx = open(os.path.join(W, "Data", "AppDbContext.cs"), encoding="utf-8").read()
cls2tab = dict(re.findall(r"DbSet<(\w+)> (\w+)", ctx))
cls2tab.setdefault("AppUser", "AspNetUsers")
for f in os.listdir(os.path.join(W, "Models")):
    s = open(os.path.join(W, "Models", f), encoding="utf-8").read()
    for cm in re.finditer(r"public (?:sealed )?class (\w+)[^{]*\{(.*?)\n\}", s, re.S):
        t = cls2tab.get(cm.group(1))
        if not t: continue
        for pm in re.finditer(r"/// <summary>(.*?)</summary>\s*(?:\[[^\]]*\]\s*)*public [\w?<>]+ (\w+)", cm.group(2), re.S):
            desc.setdefault(t, {})[pm.group(2)] = " ".join(re.sub(r"<[^>]+>", "", pm.group(1)).replace("///", "").split())
DOC = {
 "Articles": {"Id": "ID", "Title": "タイトル", "Slug": "URL に使う識別子。/knowledge/{Slug}", "Summary": "一覧カードと検索結果の要約。未入力なら本文の冒頭", "Body": "Markdown 原文",
   "Visibility": "公開範囲(0 公開 / 1 リンク限定 / 2 登録者限定 / 3 非公開)", "Status": "公開状態(0 下書き / 1 公開中 / 2 アーカイブ)", "ShareToken": "リンク限定の共有トークン。/s/{ShareToken}。再発行で失効",
   "CategoryId": "カテゴリ。削除時は SET NULL", "AuthorId": "執筆者", "CreatedAt": "作成日時(UTC)", "UpdatedAt": "更新日時(UTC、SaveChanges で自動更新)", "PublishedAt": "初めて公開中にした日時",
   "ViewCount": "閲覧数(本文表示時に直接 UPDATE で加算)", "IsPinned": "一覧の先頭に固定"},
 "Tickets": {"Id": "ID", "TicketNo": "受付番号 REQ-yyyyMM-0001", "Title": "件名", "Body": "相談内容", "RequestType": "0 相談 / 1 見積 / 2 開発 / 3 調査 / 4 研修 / 9 その他",
   "Status": "0 受付 / 1 内容確認中 / 2 対応中 / 3 返信待ち / 4 完了 / 5 クローズ / 6 お断り", "Priority": "0 低 / 1 中 / 2 高 / 3 緊急", "RequesterName": "依頼者名(個人情報。公開側に出さない)",
   "RequesterEmail": "メール(個人情報)", "RequesterCompany": "会社名(個人情報)", "RequesterPhone": "電話(個人情報)", "BudgetNote": "予算の目安", "DesiredDate": "希望期日",
   "AccessKeyHash": "照会キーの SHA-256(16 進小文字)。平文は保存しない", "OwnerUserId": "ログイン中に発行された場合の利用者", "AssigneeId": "担当者(管理者)",
   "Visibility": "公開範囲。発行時は必ず 3(非公開)", "PublicSummary": "公開用の要約。非公開以外にするとき必須", "CreatedAt": "受付日時(UTC)", "UpdatedAt": "更新日時(UTC)",
   "ClosedAt": "完了・クローズ・お断りにした日時", "SourceIp": "発行元 IP(公開側に出さない)"},
 "AspNetUsers": {"Id": "利用者 ID(GUID 文字列)", "DisplayName": "表示名", "Company": "会社名・組織名", "CreatedAt": "登録日時", "LastLoginAt": "最終ログイン", "IsActive": "有効(無効だとログイン不可)",
   "UserName": "ユーザー名(メールアドレス)", "NormalizedUserName": "正規化ユーザー名", "Email": "メールアドレス", "NormalizedEmail": "正規化メール", "EmailConfirmed": "メール確認済み(本システムでは確認しない)",
   "PasswordHash": "パスワードハッシュ(Identity 標準)", "SecurityStamp": "セキュリティスタンプ", "ConcurrencyStamp": "同時更新検知", "PhoneNumber": "電話番号(未使用)", "PhoneNumberConfirmed": "電話確認済み",
   "TwoFactorEnabled": "二要素認証(未使用)", "LockoutEnd": "ロックアウト終了日時", "LockoutEnabled": "ロックアウト有効", "AccessFailedCount": "連続失敗回数(10 回でロック)"},
 "AspNetRoles": {"Id": "ロール ID", "Name": "ロール名(Admin / Member)", "NormalizedName": "正規化名", "ConcurrencyStamp": "同時更新検知"},
 "AspNetUserRoles": {"UserId": "利用者", "RoleId": "ロール"}, "AspNetRoleClaims": {"Id": "ID", "RoleId": "ロール", "ClaimType": "クレーム種別", "ClaimValue": "クレーム値"},
 "AspNetUserClaims": {"Id": "ID", "UserId": "利用者", "ClaimType": "クレーム種別", "ClaimValue": "クレーム値"},
 "AspNetUserLogins": {"LoginProvider": "外部ログインのプロバイダー(未使用)", "ProviderKey": "プロバイダー側キー", "ProviderDisplayName": "表示名", "UserId": "利用者"},
 "AspNetUserTokens": {"UserId": "利用者", "LoginProvider": "プロバイダー", "Name": "トークン名", "Value": "値"},
 "TicketSequences": {"YearMonth": "年月 yyyyMM", "LastNumber": "その月の最終番号"},
 "ArticleTags": {"ArticleId": "記事", "TagId": "タグ"},
 "AuditLogs": {"ActorName": "実行者", "Action": "操作種別(例 ticket.status、ticket.visibility)", "EntityType": "対象の種類", "EntityId": "対象の ID", "Detail": "内容(例 Private -> Public)"},
 "ServiceOfferings": {"DefaultRequestType": "依頼フォームで既定にする依頼種別"}, "SiteSettings": {"Key": "設定キー(主キー)", "Value": "表示文言"},
 "Skills": {"Category": "分類"}, "WorkItems": {"Period": "期間", "Summary": "概要"},
 "TicketAttachments": {"FileName": "元のファイル名", "ContentType": "MIME 種別", "Size": "バイト数", "IsInternal": "true の添付は依頼者の照会画面に出さず、依頼者側からダウンロードできない"},
 "TicketComments": {"AuthorName": "投稿者名"}, "TicketEvents": {"EventType": "種別(created / status / visibility など)", "ActorName": "実行者"},
}
for t, d in DOC.items():
    for k, v in d.items(): desc.setdefault(t, {}).setdefault(k, v)
GEN = {"Id": "ID", "CreatedAt": "作成日時(UTC)", "UpdatedAt": "更新日時(UTC)", "SortOrder": "並び順", "Name": "名称", "Slug": "URL 用の識別子(一意)", "Title": "タイトル", "Description": "説明",
       "IsActive": "表示する / 有効", "Visibility": "公開範囲", "TicketId": "チケット", "Body": "本文", "Note": "補足"}
for t, v in tables.items():
    for col in v["cols"]:
        col.append(desc.get(t, {}).get(col[0], "") or GEN.get(col[0], ""))
TJ = {"AspNetRoles": "ロール(Identity)", "AspNetUsers": "利用者(Identity + AppUser)", "AuditLogs": "監査ログ", "Categories": "記事カテゴリ", "ServiceOfferings": "提供メニュー",
      "SiteSettings": "サイト設定(表示文言)", "Skills": "スキル", "Tags": "タグ", "TicketSequences": "受付番号の月次カウンタ", "WorkItems": "実績", "AspNetRoleClaims": "ロールのクレーム(Identity)",
      "AspNetUserClaims": "利用者のクレーム(Identity)", "AspNetUserLogins": "外部ログイン(Identity)", "AspNetUserRoles": "利用者とロールの対応(Identity)", "AspNetUserTokens": "利用者トークン(Identity)",
      "Tickets": "依頼チケット", "Articles": "ナレッジ記事", "TicketAttachments": "チケット添付ファイル", "TicketComments": "チケットのやり取り", "TicketEvents": "チケットの履歴", "ArticleTags": "記事とタグの対応"}

SYS = "IT Knowledge Hub"
SUB = "IT 全般の情報共有(ナレッジ記事)とお仕事依頼の受付(チケット)を 1 つにまとめた Web サイト。ASP.NET Core 10 + 専用 SQL Server インスタンス"
COVER = [["版数", "第 1.0 版"], ["発行日", "2026-10-25"], ["対象", "IT Knowledge Hub(ItHub.Web、net10.0)"],
         ["動作環境", "Windows ・ .NET 10 SDK ・ SQL Server LocalDB 専用インスタンス (localdb)\\ItHub ・ モダンブラウザー"]]
def img(n, cap, d, width=None):
    b = {"img": I + n, "cap": cap, "desc": d}
    if width: b["width"] = width
    return b
def sec(t, b, brk=False): return {"title": t, "break": brk, "blocks": b}

pub = [("P-01", "トップ", "/"), ("P-02", "ナレッジ一覧", "/knowledge"), ("P-03", "記事本文", "/knowledge/{slug}"), ("P-04", "登録者限定の案内", "/knowledge/{slug}(未ログイン)"),
       ("P-05", "共有リンク記事", "/s/{token}"), ("P-06", "実績", "/home/works"), ("P-07", "プロフィール", "/home/about"), ("P-08", "依頼フォーム", "/request"),
       ("P-09", "受付完了", "/request/complete"), ("P-10", "依頼状況の照会", "/track"), ("P-11", "照会結果", "/track(POST)"), ("P-12", "個人情報の取り扱い", "/home/privacy"),
       ("P-13", "ログイン", "/account/login"), ("P-14", "メンバー登録", "/account/register"), ("P-15", "権限がありません", "/account/denied"), ("P-16", "ステータス(404 等)", "/home/status/{code}"),
       ("P-17", "エラー", "/home/error")]
adm = [("A-01", "ダッシュボード", "/Admin"), ("A-02", "依頼チケット一覧", "/Admin/Tickets"), ("A-03", "チケット詳細", "/Admin/Tickets/Details/{id}"), ("A-04", "ナレッジ記事一覧", "/Admin/Articles"),
       ("A-05", "記事の作成・編集", "/Admin/Articles/Create, /Edit/{id}"), ("A-06", "カテゴリ / タグ", "/Admin/Taxonomy"), ("A-07", "提供メニュー", "/Admin/Offerings"), ("A-08", "実績", "/Admin/Works"),
       ("A-09", "スキル", "/Admin/Skills"), ("A-10", "サイト設定", "/Admin/Settings"), ("A-11", "メンバー", "/Admin/Members"), ("A-12", "操作履歴", "/Admin/Audit")]

fs = {"system": SYS, "doc": "機能説明書", "subtitle": SUB, "out": "../機能説明書.pdf", "cover": COVER, "chapters": []}
C = fs["chapters"]
C.append({"title": "はじめに", "sections": [
    sec("本書の目的", [{"p": "本書は「IT Knowledge Hub」の公開側画面と管理コンソールの全画面について、画面イメージとともに機能と操作を説明する。"},
        {"p": "画面イメージは、アプリを http://localhost:5392 で起動し、撮影専用のデータベース ItHubDb_DocShot(初期データを自動投入、撮影後に削除)に対して Edge(headless)で取得した。依頼チケットの発行・照会キーの再発行・保存など状態を変える操作は行っていない。画面の記事・依頼・依頼者はすべて初期データの架空のものである。画面は既定でダークテーマで表示される。"}]),
    sec("システムの概要", [{"p": "IT 情報共有プラットフォーム(調査結果・構築記録を記事として読み手ごとに公開範囲を変えて公開)と、お仕事依頼の受付窓口(相談・見積・開発などをチケットとして発行し、受付から完了までのやり取りを 1 件に集約)を 1 つのサイトに統合している。IaaS 公開を想定しつつ、ローカル環境だけで動作確認できる。外部 CDN は使わない。"},
        {"items": [("公開範囲の管理", "記事・実績・チケットを「公開 / リンク限定 / 登録者限定 / 非公開」の 4 段階で管理し、公開状態(下書き / 公開中 / アーカイブ)とは別の軸で持つ。範囲外は 404 で存在を伏せる。"),
                   ("ナレッジ", "キーワード検索、カテゴリ / タグ絞り込み、並び替え、Markdown 描画・自動目次・関連記事、共有 URL。"),
                   ("依頼チケット", "依頼フォームから受付番号 REQ-yyyyMM-0001 を発行し、照会キーでログイン不要の進捗照会・追記ができる。添付ファイル 1 件可。"),
                   ("管理コンソール", "チケット対応(状態変更・返信・社内メモ・担当・公開範囲切替・照会キー再発行)、記事、カテゴリ / タグ、提供メニュー、実績、スキル、サイト設定、メンバー、操作履歴。"),
                   ("セキュリティ", "CSRF、連投制限、自動投稿よけ、添付制限、Markdown の生 HTML 抑止、セキュリティヘッダー、監査ログ。")], "head": "主な機能"}]),
    sec("動作環境と起動", [{"table": {"head": ["項目", "内容"], "widths": ["34mm", ""], "rows": [["サーバー", ".NET 10 SDK。dotnet run(Kestrel)"], ["データベース", "SQL Server LocalDB の専用インスタンス (localdb)\\ItHub、DB 名 ItHubDb"],
        ["URL", "http://localhost:5285(start.cmd)。launchSettings では https 7285 / http 5285"], ["ブラウザー", "モダンブラウザー。ダーク / ライトのテーマ切替あり"]]}},
        {"ul": ["start.cmd(ダブルクリック、PowerShell からは .\\start.cmd)で、専用インスタンスの確認・作成 → ビルド → http://localhost:5285 で起動しブラウザーを開く。", "初回起動でマイグレーション適用と初期データ投入(ロール、初期ユーザー、サイト設定、カテゴリ / タグ、記事 10、提供メニュー 5、実績 5、スキル 9、サンプル依頼 5)を行う。",
                "停止はコンソールで Ctrl + C。stop-db.cmd で専用インスタンスを停止、reset-db.cmd で DB を削除(次回起動で再作成)、test.cmd で自動テスト 110 件。"]}]),
    sec("利用者とアカウント", [{"table": {"head": ["利用者", "ログイン", "できること"], "widths": ["30mm", "16mm", ""], "rows": [["訪問者", "不要", "公開記事の閲覧、依頼チケットの発行、受付番号と照会キーによる進捗照会"],
        ["メンバー(Member)", "必要", "上記に加え、登録者限定の記事・実績の閲覧"], ["管理者(Admin)", "必要", "すべての閲覧と管理コンソールの操作"]]}},
        {"p": "初期アカウントとして管理者(admin@localhost)とメンバー(member@localhost)が作成される。パスワードは appsettings.json の Seed セクションにある(本書には記載しない。公開前に必ず変更する)。メンバー登録はメールアドレスと表示名だけで完了する自己登録方式(メール確認なし)。"}]),
    sec("用語", [{"items": [("公開範囲", "誰に見せるか。公開 / リンク限定 / 登録者限定 / 非公開。"), ("公開状態", "出せる状態か。下書き / 公開中 / アーカイブ。公開中でなければ表示されない。"),
        ("受付番号", "依頼チケットの識別子 REQ-yyyyMM-0001(月ごとに 1 から)。"), ("照会キー", "依頼者が進捗照会に使う 16 文字の鍵 XXXX-XXXX-XXXX-XXXX。ハッシュのみ保存。"),
        ("共有トークン", "リンク限定記事の URL /s/{token} に含まれる 32 文字の鍵。"), ("公開用の要約", "依頼を実績として公開するときに管理者が書く、個人情報を含まない説明。"),
        ("社内メモ", "依頼者に見せないコメント。"), ("スラッグ", "記事などの URL に使う半角英小文字・数字・ハイフンの識別子。")], "head": "用語"}]),
]})
C.append({"title": "画面構成", "sections": [
    sec("画面一覧(公開側)", [{"table": {"head": ["画面 ID", "画面名", "URL"], "widths": ["16mm", "50mm", ""], "rows": [list(x) for x in pub]}}]),
    sec("画面一覧(管理コンソール、Admin ロールのみ)", [{"table": {"head": ["画面 ID", "画面名", "URL"], "widths": ["16mm", "50mm", ""], "rows": [list(x) for x in adm]}}]),
    sec("画面遷移", [{"diagram": """<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 780 250' width='100%' font-family='Meiryo UI, sans-serif' font-size='11'>
<defs><marker id='a' markerWidth='8' markerHeight='8' refX='7' refY='4' orient='auto'><path d='M0,0 L8,4 L0,8 z' fill='#52606d'/></marker></defs>
<g fill='#eef3fb' stroke='#1e5aa8'><rect x='10' y='20' width='100' height='38' rx='5'/><rect x='140' y='20' width='110' height='38' rx='5'/><rect x='280' y='20' width='110' height='38' rx='5'/>
<rect x='140' y='80' width='110' height='38' rx='5'/><rect x='280' y='80' width='110' height='38' rx='5'/><rect x='420' y='80' width='110' height='38' rx='5'/><rect x='560' y='80' width='110' height='38' rx='5'/>
<rect x='420' y='20' width='110' height='38' rx='5'/><rect x='560' y='20' width='110' height='38' rx='5'/></g>
<g text-anchor='middle'><text x='60' y='43'>トップ</text><text x='195' y='43'>ナレッジ一覧</text><text x='335' y='43'>記事本文</text><text x='475' y='43'>ログイン</text><text x='615' y='43'>登録者限定記事</text>
<text x='195' y='103'>依頼フォーム</text><text x='335' y='103'>受付完了</text><text x='475' y='103'>依頼状況の照会</text><text x='615' y='103'>照会結果・追記</text></g>
<g stroke='#52606d' fill='none' marker-end='url(#a)'><line x1='110' y1='39' x2='138' y2='39'/><line x1='250' y1='39' x2='278' y2='39'/><line x1='390' y1='39' x2='418' y2='39'/><line x1='530' y1='39' x2='558' y2='39'/>
<line x1='60' y1='58' x2='140' y2='95'/><line x1='250' y1='99' x2='278' y2='99'/><line x1='390' y1='99' x2='418' y2='99'/><line x1='530' y1='99' x2='558' y2='99'/></g>
<text x='392' y='32' font-size='10'>限定記事</text><text x='398' y='92' font-size='10'>番号+キー</text>
<rect x='10' y='140' width='760' height='100' rx='6' fill='#f7faf9' stroke='#1b7a5a'/><text x='22' y='160' font-weight='bold'>管理コンソール(/Admin、Admin ロールのみ。未ログインはログインへ、メンバーは「権限がありません」)</text>
<text x='22' y='182'>左メニュー: 依頼(ダッシュボード / 依頼チケット)、情報共有(ナレッジ記事 / カテゴリ・タグ)、サイト(提供メニュー / 実績 / スキル / サイト設定)、運用(メンバー / 操作履歴)</text>
<text x='22' y='204'>チケット一覧 → チケット詳細(状態変更・返信/社内メモ・公開範囲・担当と優先度・照会キー再発行・添付取得)。記事一覧 → 作成/編集。</text>
<text x='22' y='226'>上部: 「公開サイトを見る」、ログイン中のメール、ログアウト、テーマ切替。</text></svg>""", "cap": "画面遷移", "desc": "訪問者は記事を読み、依頼フォームから発行した受付番号と照会キーで進捗を照会する。登録者限定記事はログインで閲覧できる。管理者は管理コンソールの左メニューから各画面を開く。"}]),
    sec("共通レイアウト", [img("p17_トップ_テーマ切替.png", "公開側の共通ヘッダー(ライトテーマに切り替えた状態)", "上部ヘッダーにサイト名・タグライン、ナレッジ・実績・プロフィール・依頼状況の照会・ログイン(ログイン後は「管理」(管理者のみ)・ログアウト)、「依頼する」ボタン、テーマ切替(☀/☾)を並べる。狭い画面ではメニューボタン(≡)で開閉する。"),
        {"items": [("テーマ切替", "ダーク / ライトを切り替える(ブラウザー側の表示設定のみ)。"), ("フッター", "サイト名、コンテンツ(ナレッジ一覧・実績・プロフィール)、お仕事のご依頼(依頼チケットを発行・依頼状況を照会・連絡先)。"),
                   ("メッセージ", "処理結果を画面上部に表示する(_Flash)。"), ("noindex", "公開範囲が「公開」でないページと照会・完了・管理画面には robots noindex, nofollow を出す。")], "head": "要素"}]),
]})
C.append({"title": "公開側の画面(ナレッジ・サイト)", "sections": [
    sec("トップ", [img("p01_トップ_1.png", "トップ(上部)", "ヒーロー(見出し・リード文・「依頼チケットを発行する」「ナレッジを見る」・公開ナレッジ数などの数値)と「ご依頼いただけること」(提供メニュー)を表示する。"),
        img("p01_トップ_2.png", "トップ(中段)", "ご依頼から完了までの流れ(チケットを発行 → 状況を確認 → 完了・納品)と最新のナレッジを表示する。"),
        img("p01_トップ_3.png", "トップ(下段)", "実績と「公開しているご依頼の記録」(受付番号・種別・公開用の要約・状態・受付日。依頼者名・連絡先・本文は出さない)、相談への誘導を表示する。")]),
    sec("ナレッジ一覧", [img("p02_ナレッジ一覧.png", "ナレッジ一覧(未ログイン)", "キーワード・並び順で検索し、カテゴリ / タグで絞り込む。記事カード(カテゴリ・公開範囲のラベル・タイトル・要約・タグ・日付・閲覧数)を 9 件ずつ表示する。未ログインでは公開記事だけが載る。"),
        img("p03_ナレッジ検索.png", "キーワード検索(「SQL」・よく読まれた順)", "検索語に一致する記事だけを表示した例。「絞り込みを解除」で戻る。"),
        img("m02_ナレッジ一覧_メンバー.png", "ナレッジ一覧(メンバーでログイン)", "メンバーには登録者限定の記事も一覧に載る。リンク限定・非公開は載らない。"),
        {"items": [("キーワード", "タイトル・本文などの部分一致(LIKE)。"), ("並び順", "新しい順 / よく読まれた順 / 古い順。"), ("カテゴリ / タグ", "選ぶと絞り込む。「すべて」で解除。"), ("ページ送り", "前へ / 次へ(9 件ごと)。")], "head": "要素"}]),
    sec("記事本文", [img("p04_記事本文_1.png", "記事本文(上部)", "カテゴリ・公開範囲・日付・閲覧数、タイトル、Markdown を描画した本文と、右側に見出しから作った目次を表示する。"),
        img("p04_記事本文_2.png", "記事本文(下部)", "タグ、関連する記事、「この内容について相談したい」(依頼フォームへの導線)を表示する。"),
        img("a20_記事本文_管理者表示_1.png", "記事本文(管理者で表示)", "管理者には共有 URL のコピーと「編集」へのリンクが表示される。"),
        {"p": "本文を表示するたびに閲覧数を加算する。外部リンクには新しいタブで開く属性を自動で付ける。公開範囲に合わない記事は 404 を返す。"}]),
    sec("登録者限定・リンク限定・非公開の記事", [img("p05_登録者限定_未ログイン.png", "登録者限定記事(未ログイン)", "未ログインではタイトルと要約だけの案内画面を出し、「メンバー登録する」「ログイン」へ誘導する。本文は表示しない。"),
        img("m01_登録者限定_メンバー.png", "登録者限定記事(メンバーでログイン)", "ログイン済みメンバーには本文を表示する。"),
        img("p06_共有リンク記事_1.png", "リンク限定記事(共有 URL /s/{token})", "リンク限定記事は共有 URL でだけ開ける。注意書きを表示する。"),
        img("p07_リンク限定を直接開く_404.png", "リンク限定記事を通常の URL で開いたとき", "共有トークンなしでは 404(ページが見つかりません)になり、存在を伏せる。非公開・下書きの記事も管理者以外は 404。"),
        img("a19_非公開下書き_管理者表示.png", "非公開・下書きの記事(管理者で表示)", "管理者だけは公開範囲・公開状態に関係なく本文を確認できる。")]),
    sec("実績・プロフィール・個人情報", [img("p08_実績.png", "実績", "実績カード(閲覧者に見える公開範囲のもののみ)と、公開しているご依頼の記録を表示する。"),
        img("p09_プロフィール.png", "プロフィール", "オーナーの紹介、できること(提供メニュー)、仕事の進め方、スキル(分類別・習熟度)、連絡先を表示する。"),
        img("p12_個人情報の取り扱い.png", "個人情報の取り扱い", "取得する情報、利用目的、公開範囲、照会キーについて、保管期間と削除、第三者提供を説明する(検証用のサンプル文面)。")]),
]})
C.append({"title": "公開側の画面(依頼・アカウント)", "sections": [
    sec("依頼フォーム", [img("p10_依頼フォーム.png", "お仕事のご依頼(依頼フォーム)", "ご依頼の種別、件名、ご相談内容、連絡先、予算、希望期日、添付ファイル、個人情報の同意を入力して「この内容で依頼チケットを発行する」。右側に提供メニュー、預かる情報の扱い、照会への導線を表示する。"),
        {"items": [("ご依頼の種別", "相談・壁打ち / 見積依頼 / 開発・構築 / 調査・レポート作成 / 研修・勉強会 / その他。"), ("件名 *・ご相談内容 *", "必須。相談内容は Markdown 可(生 HTML は無効)。"),
                   ("お名前 *・メールアドレス *", "必須。"), ("会社名・組織名 / 電話番号 / ご予算の目安 / ご希望の期日", "任意。"),
                   ("添付ファイル", "1 ファイル・20MB まで。拡張子 .pdf .png .jpg .jpeg .gif .webp .txt .md .csv .xlsx .xls .docx .doc .pptx .ppt .zip .log .json の 18 種。管理者以外は閲覧できない。"),
                   ("個人情報の取り扱いに同意 *", "同意しないとエラー。"), ("発行する", "受付番号を採番し、照会キーを生成して状態「受付」・公開範囲「非公開」で保存し、受付完了画面へ。連投は 5 回 / 10 分まで(超えると 429)。画面に出さない入力欄(Website)が埋まっていれば保存せず受け流す。")], "head": "入力項目"},
        {"note": "依頼の発行は状態を変える操作のため、本書の作成では送信していない。受付完了画面(受付番号と照会キーを一度だけ表示、コピーボタン、この後の流れ、照会への導線)は撮影していない。"}]),
    sec("依頼状況の照会", [img("p11_進捗照会.png", "依頼状況の照会", "受付番号と照会キーを入力して「照会する」。ログインは不要。"),
        {"items": [("受付番号", "REQ-yyyyMM-0001。"), ("照会キー", "大文字小文字とハイフンの違いは吸収する。"), ("照会する", "一致すれば照会結果を表示する。失敗時はどちらが違うかを伝えない。20 回 / 10 分まで。")], "head": "入力項目"},
        {"p": "照会結果画面では、進捗バー、依頼内容、やり取り(社内メモを除く)、依頼者に見せる履歴、追記フォーム(「追記する」「送信する」)、添付のダウンロードを表示する。追記・ダウンロードのたびに番号とキーを検証する。"},
        {"note": "照会結果は照会キーが必要だが、キーは発行時にしか表示されずハッシュで保存されるため(初期データのキーも不明)、照会キーの発行・再発行をせずには表示できない。このため撮影していない。"}]),
    sec("ログイン・メンバー登録・権限なし", [img("p13_ログイン.png", "ログイン", "メールアドレスとパスワード、ログイン状態を保持する を入力して「ログイン」。失敗時はどちらが誤りかを伝えない。10 回失敗でロックアウト。"),
        img("p14_メンバー登録.png", "メンバー登録", "メールアドレス、表示名、会社名・組織名(任意)、パスワード、確認を入力して「登録する」。パスワードは 8 文字以上(記号は不要)。登録後は登録者限定のコンテンツを閲覧できる。"),
        img("m03_メンバーで管理画面_拒否.png", "権限がありません", "メンバーで管理コンソールを開いたときの画面。「トップへ戻る」「別のアカウントでログイン」。"),
        img("p16_未ログインで管理画面.png", "未ログインで管理コンソールを開いたとき", "ログイン画面へ誘導され、ログイン後に元の画面へ戻る。"),
        img("p15_ステータス404.png", "ステータス画面(404)", "存在しない URL や権限外の記事を開いたときの共通画面。429(連投制限)なども同じ画面で案内する。")]),
]})
C.append({"title": "管理コンソール(依頼チケット)", "sections": [
    sec("ダッシュボード", [img("a01_ダッシュボード.png", "ダッシュボード", "未対応の依頼(うち新規受付)、今月の受付、記事数(下書き)、登録者のタイル、依頼の状態内訳、記事の公開範囲内訳、最近の依頼、最近更新した記事、最近の操作履歴を表示する。"),
        {"items": [("記事を書く", "記事の作成へ。"), ("未対応を見る", "未対応のチケット一覧へ。"), ("左メニュー", "依頼 / 情報共有 / サイト / 運用 の 4 グループ。"), ("上部", "公開サイトを見る、ログイン中のメール、ログアウト、テーマ切替。")], "head": "要素"}]),
    sec("依頼チケット一覧", [img("a02_チケット一覧.png", "依頼チケット一覧", "検索語、状態、種別、公開範囲、未対応のみ で絞り込み、受付番号・件名・依頼者・担当・受付日・状態などを表示する。")]),
    sec("チケット詳細", [img("a03_チケット詳細_返信待ち.png", "チケット詳細(返信待ち・非公開)", "左にご依頼内容、やり取り(返信・社内メモ)と投稿欄、履歴。右に状態の変更、公開範囲、担当と優先度、依頼者情報(非公開)、照会キーの再発行を表示する。"),
        img("a04_チケット詳細_公開済み.png", "チケット詳細(完了・公開済み)", "実績として公開したチケット。公開範囲が「公開」で、公開用の要約が入っている。"),
        {"items": [("状態を変更", "許可された遷移先だけを選べる。補足は履歴に残り、依頼者の照会画面にも表示される。"), ("投稿する", "返信を投稿する。「社内メモとして保存する」をオンにすると依頼者には表示されない。"),
                   ("公開範囲を更新", "公開範囲と公開用の要約。非公開以外にするときは要約が必須(依頼本文がそのまま公開されることはない)。変更は監査ログに記録。"),
                   ("担当と優先度", "担当者(管理者)と優先度(低 / 中 / 高 / 緊急)を更新する。"), ("依頼者情報(非公開)", "お名前・メール・会社名・電話・予算・希望期日・受付日時・最終更新・送信元 IP。管理コンソールだけに表示。"),
                   ("照会キーを再発行する", "新しいキーを発行して一度だけ表示し、以前のキーは無効にする(監査ログに記録)。"), ("添付", "添付があればファイル名からダウンロードできる。")], "head": "要素"},
        {"note": "状態遷移: 受付 → 内容確認中 / 対応中 / お断り、内容確認中 → 対応中 / 返信待ち / お断り、対応中 → 返信待ち / 完了 / お断り、返信待ち → 対応中 / 完了 / お断り、完了 → クローズ / 対応中、クローズ → 対応中、お断り → 内容確認中。"}]),
]})
C.append({"title": "管理コンソール(情報共有・サイト・運用)", "sections": [
    sec("ナレッジ記事一覧", [img("a05_記事一覧.png", "ナレッジ記事一覧", "検索、公開範囲、公開状態、カテゴリで絞り込み、タイトル・閲覧数・更新日などを表示する。「記事を新規作成」、各行の「表示」。")]),
    sec("記事の作成・編集", [img("a06_記事作成.png", "記事の作成", "タイトル、スラッグ、要約、本文(Markdown)、公開設定、分類を入力して保存する。"),
        img("a07_記事編集_リンク限定.png", "記事の編集(リンク限定)", "右側の公開設定(公開範囲・公開状態・一覧の先頭に固定)、分類(カテゴリ・タグ)、共有 URL(リンク限定用、コピー)。下部に「共有URLを再発行」「記事を削除」。"),
        {"items": [("タイトル *", "記事のタイトル。"), ("スラッグ (URL)", "半角英小文字・数字・ハイフン。空なら自動生成(日本語のみでも空にならない)。変更すると旧 URL は使えない。"), ("要約", "一覧カードに表示。未入力なら本文の冒頭。"),
                   ("本文 (Markdown) *", "表・チェックリスト・脚注・見出し ID 自動付与などの拡張記法が使える。"), ("公開範囲 / 公開状態", "別々に設定する。公開中にした最初の日時を公開日とする。変更は監査ログに記録。"),
                   ("一覧の先頭に固定", "ナレッジ一覧の先頭に表示する。"), ("カテゴリ / タグ", "カテゴリは 1 つ、タグは複数。"), ("共有URLを再発行", "トークンを作り直し、以前の URL を無効にする。"), ("記事を削除", "確認のうえ削除する(監査ログに記録)。")], "head": "入力項目"}]),
    sec("カテゴリ / タグ", [img("a08_カテゴリとタグ.png", "カテゴリ / タグ", "カテゴリ(名称・スラッグ・記事数)とタグの一覧と、追加・編集フォーム。使用件数を表示する。"),
        img("a09_カテゴリ編集.png", "カテゴリの編集", "一覧の名称を選ぶと編集モードになる。名称・スラッグ・並び順・色・説明を入力して「保存する」。「新規追加に切り替え」で追加モード、「削除」で削除(記事は未分類になる)。")]),
    sec("提供メニュー", [img("a10_提供メニュー.png", "提供メニュー", "トップと依頼フォームに並ぶ「ご依頼いただけること」の一覧(順・タイトル・目安・既定の種別・状態)と入力フォーム。"),
        img("a11_提供メニュー編集.png", "提供メニューの編集", "アイコン、タイトル、説明、目安価格、目安期間、既定の依頼種別、並び順、公開サイトに表示する を入力して「保存する」。")]),
    sec("実績", [img("a12_実績管理.png", "実績", "実績の一覧(順・タイトル・顧客 / 期間・公開範囲)。公開範囲を 1 件ずつ設定する。取引先が特定できる情報は非公開または登録者限定に置く。"),
        img("a13_実績編集.png", "実績の編集", "タイトル、顧客表記、期間、概要、使用技術(カンマ区切り)、公開範囲、並び順を入力して「保存する」。公開範囲の変更は監査ログに記録。")]),
    sec("スキル", [img("a14_スキル.png", "スキル", "プロフィールに表示するスキルの一覧(順・分類・スキル名・習熟度)。"),
        img("a15_スキル編集.png", "スキルの編集", "分類、スキル名、習熟度(1〜5)、並び順、補足を入力して「保存する」。")]),
    sec("サイト設定", [img("a16_サイト設定.png", "サイト設定", "公開サイトの表示文言(キーごとの説明と値)を編集して「保存する」。保存すると次の表示から反映される。下部に日時の扱い(UTC で保存しローカル時刻で表示)の注記を表示する。"),
        {"table": {"head": ["キー", "表示場所"], "widths": ["50mm", ""], "rows": [["Site.Name", "ヘッダー、ページタイトル"], ["Site.Tagline", "サイト名の下の短い説明"], ["Hero.Title / Hero.Lead", "トップの見出しとリード文"],
            ["Owner.Name / Owner.Role / Owner.Bio", "プロフィール"], ["Contact.Email", "フッター、プロフィール"], ["Contact.ResponseNote", "トップ、依頼フォーム、受付完了の返信目安"], ["Site.FooterNote", "フッターの注記"]]}}]),
    sec("メンバー", [img("a17_メンバー.png", "メンバー", "登録者の一覧(表示名・メールアドレス・権限・依頼数・登録日・最終ログイン・状態)。権限バッジをクリックすると Admin / Member の付与・剥奪、状態ボタンで有効化 / 無効化を切り替える。自分自身の管理者権限は外せない。操作は監査ログに記録。")]),
    sec("操作履歴", [img("a18_操作履歴.png", "操作履歴(監査ログ)", "公開範囲の変更、権限操作、照会キー再発行、記事削除などの記録(日時・操作・対象・内容・実行者)。操作の種類で絞り込む。直近 200 件を表示する。")]),
]})
C.append({"title": "メッセージ・注意事項", "sections": [
    sec("主なメッセージと対処", [{"table": {"head": ["状況・メッセージ", "原因と対処"], "widths": ["66mm", ""], "rows": [
        ["404 ページが見つかりません", "URL の誤り、または公開範囲により表示できない記事(存在を伏せる仕様)。"], ["権限がありません", "管理コンソールはメンバーでは使えない。管理者でログインし直す。"],
        ["429(短時間に何度も送信)", "依頼は 5 回 / 10 分、照会は 20 回 / 10 分まで。時間をおいて再試行する。"], ["照会できない", "受付番号または照会キーが違う(どちらかは伝えない)。紛失時は管理者が再発行する。"],
        ["メールアドレスまたはパスワードが正しくありません", "入力を確認する。10 回失敗でロックアウト。無効化されたアカウントはログインできない。"],
        ["公開用の要約が必要", "チケットを非公開以外にするときは要約を入力する。"], ["この状態からは変更できません", "許可されていない状態遷移。"], ["添付ファイルのエラー", "拡張子かサイズ(20MB)の制限を超えている。"]]}}]),
    sec("制限", [{"ul": ["メール送信は未実装(受付番号と照会キーは完了画面の表示のみ)。", "全文検索は LIKE による部分一致。", "クライアント側の入力検証スクリプトは無く、検証はサーバー側のみ。", "利用者アカウントの削除機能は無く、無効化で運用する。", "依頼フォームの添付は 1 件のみ。記事本文への画像アップロード UI は無い。"]}]),
]})
json.dump(fs, open(os.path.join(OUT, "機能説明書.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)

# ============================== システム仕様書 ==============================
ss = {"system": SYS, "doc": "システム仕様書", "subtitle": SUB, "out": "../システム仕様書.pdf", "cover": COVER, "chapters": []}
S = ss["chapters"]
S.append({"title": "システム概要", "sections": [
    sec("目的と範囲", [{"p": "IT 情報共有(ナレッジ記事)とお仕事依頼の受付(チケット)を 1 サイトに統合し、「記事を読んだ人がそのまま相談に進める」導線を作る。中心的な関心事は、公開してよい情報とそうでない情報を取り違えずに扱うこと(公開範囲の設計)である。"},
        {"items": [("範囲", "記事の公開範囲管理と閲覧、チケット発行・照会・対応、提供メニュー・実績・スキル・表示文言の管理、メンバー・ロール管理、監査ログ。"),
                   ("対象外", "メール送信、全文検索インデックス、クライアント側検証、利用者の削除、複数添付、画像アップロード、多言語、スケールアウト(単一ノード前提)。"),
                   ("前提", "ローカル検証は専用 LocalDB インスタンス (localdb)\\ItHub。IaaS では SQL Server Express / Standard の名前付きインスタンスへ接続文字列の差し替えで移行し、Production 環境で動かす。")], "head": "区分"}]),
    sec("利用者", [{"table": {"head": ["利用者", "認証", "権限"], "widths": ["28mm", "56mm", ""], "rows": [["訪問者", "なし", "公開記事、依頼発行"], ["依頼者", "受付番号 + 照会キー(毎回検証)", "自分のチケットの照会・追記・添付取得"],
        ["メンバー", "Identity Cookie(ithub.auth)", "登録者限定の記事・実績"], ["管理者", "同上 + ロール Admin(ポリシー AdminOnly)", "管理コンソール"]]}}]),
]})
S.append({"title": "システム構成", "sections": [
    sec("構成図", [{"diagram": """<svg xmlns='http://www.w3.org/2000/svg' viewBox='0 0 780 250' width='100%' font-family='Meiryo UI, sans-serif' font-size='11'>
<defs><marker id='b' markerWidth='8' markerHeight='8' refX='7' refY='4' orient='auto'><path d='M0,0 L8,4 L0,8 z' fill='#52606d'/></marker></defs>
<rect x='10' y='40' width='110' height='60' rx='6' fill='#eef3fb' stroke='#1e5aa8'/><text x='65' y='66' text-anchor='middle'>訪問者・依頼者</text><text x='65' y='84' text-anchor='middle'>メンバー・管理者</text>
<rect x='150' y='15' width='430' height='225' rx='8' fill='#f7faf9' stroke='#1b7a5a'/><text x='162' y='34' font-weight='bold'>ItHub.Web(ASP.NET Core 10 MVC / Kestrel)</text>
<rect x='165' y='45' width='195' height='90' rx='5' fill='#e4f2ed' stroke='#1b7a5a'/><text x='175' y='63'>Controllers(公開側)</text><text x='175' y='80'>Home / Knowledge / Request</text><text x='175' y='96'>Track / Account</text><text x='175' y='112'>Areas/Admin(11 コントローラー)</text><text x='175' y='128'>Views / ViewModels</text>
<rect x='370' y='45' width='195' height='90' rx='5' fill='#e4f2ed' stroke='#1b7a5a'/><text x='380' y='63'>Services</text><text x='380' y='80'>VisibilityPolicy / ViewerContext</text><text x='380' y='96'>TicketService / TokenGenerator</text><text x='380' y='112'>MarkdownService / AttachmentStore</text><text x='380' y='128'>SiteSettings / Audit / Slugger / Fmt</text>
<rect x='165' y='145' width='400' height='85' rx='5' fill='#e4f2ed' stroke='#1b7a5a'/><text x='175' y='163'>Data: AppDbContext(EF Core 10 + Identity)/ DbSeeder / Migrations</text><text x='175' y='181'>ミドルウェア: セキュリティヘッダー / StatusCodePages / RateLimiter</text><text x='175' y='199'>認証: ASP.NET Core Identity(Cookie ithub.auth)、ポリシー AdminOnly</text><text x='175' y='217'>Markdig 1.3.2(trusted / untrusted の 2 パイプライン)</text>
<rect x='620' y='40' width='150' height='70' rx='6' fill='#eef3fb' stroke='#1e5aa8'/><text x='695' y='62' text-anchor='middle'>SQL Server LocalDB</text><text x='695' y='80' text-anchor='middle'>(localdb)\\ItHub</text><text x='695' y='98' text-anchor='middle'>ItHubDb(22 テーブル)</text>
<rect x='620' y='140' width='150' height='60' rx='6' fill='#fff8e1' stroke='#d9a400'/><text x='695' y='164' text-anchor='middle'>App_Data/attachments</text><text x='695' y='182' text-anchor='middle'>添付の実体(GUID 名)</text>
<line x1='120' y1='70' x2='148' y2='70' stroke='#52606d' marker-end='url(#b)'/><line x1='565' y1='75' x2='618' y2='75' stroke='#52606d' marker-end='url(#b)'/><line x1='565' y1='170' x2='618' y2='170' stroke='#52606d' marker-end='url(#b)'/>
</svg>""", "cap": "システム構成", "desc": "単一の ASP.NET Core アプリが公開側と管理コンソールを提供し、EF Core で専用 LocalDB インスタンスの ItHubDb を読み書きする。添付ファイルの実体は wwwroot の外の App_Data/attachments に保存する。"}]),
    sec("技術スタック", [{"table": {"head": ["区分", "採用技術・版"], "widths": ["34mm", ""], "rows": [["実行基盤", ".NET 10(net10.0)"], ["Web", "ASP.NET Core 10 MVC(Razor、サーバー描画)。自前の CSS / JS(ダーク / ライト対応)、外部 CDN なし"],
        ["データアクセス", "EF Core 10.0.12(SqlServer、Design)。マイグレーション 1 本(InitialCreate)"], ["認証", "Microsoft.AspNetCore.Identity.EntityFrameworkCore 10.0.12"], ["Markdown", "Markdig 1.3.2"],
        ["依存の上書き", "System.Security.Cryptography.Pkcs 10.0.13(推移的依存の脆弱性対策)"], ["テスト", "xUnit 2.9.3、Microsoft.AspNetCore.Mvc.Testing 10.0.12、EF Core Sqlite 10.0.12、coverlet 6.0.4"]]}}]),
    sec("フォルダー構成", [{"code": """it-knowledge-hub/
├─ start.cmd / test.cmd / reset-db.cmd / stop-db.cmd
├─ docs/  IT_Knowledge_Hub_設計書.html, IT_Knowledge_Hub_操作手順書.html
├─ ItHub.slnx
├─ src/ItHub.Web/
│  ├─ Program.cs                 DI・Identity・レート制限・ヘッダー・ルート・起動時シード
│  ├─ appsettings.json           接続文字列 / Seed / Storage / RateLimits
│  ├─ Models/                    AppUser, Content(Article ほか), Ticket(ほか), Enums, DisplayNames
│  ├─ Data/                      AppDbContext, DbSeeder, Migrations
│  ├─ Services/                  VisibilityPolicy, ViewerContext, TicketService, TokenGenerator, MarkdownService,
│  │                             AttachmentStore, SiteSettingsService, AuditService, Slugger, Fmt
│  ├─ Controllers/               Home(+PublicControllerBase), Knowledge, Request, Track, Account
│  ├─ Areas/Admin/               Controllers(AdminControllerBase, Dashboard, Tickets, Articles, Catalog, Operation), Views, ViewModels
│  ├─ Views/, ViewModels/
│  └─ wwwroot/css/site.css, js/site.js
└─ tests/ItHub.Tests/            xUnit 110 件"""}]),
]})
funcs = [("F-01", "記事一覧・検索", "KnowledgeController.Index / VisibilityPolicy.ListVisibleTo", "q, category, tag, sort, page"),
         ("F-02", "記事本文", "KnowledgeController.Details / CanView / MarkdownService", "slug"), ("F-03", "共有リンク", "KnowledgeController.Shared", "token"),
         ("F-04", "トップ・実績・プロフィール・個人情報", "HomeController", "―"), ("F-05", "依頼チケット発行", "RequestController.Index(POST) / TicketService.IssueAsync", "RequestFormViewModel + 添付"),
         ("F-06", "受付完了", "RequestController.Complete(TempData で番号とキーを一度だけ表示)", "―"), ("F-07", "進捗照会", "TrackController.Index(POST) / FindForRequesterAsync", "ticketNo, accessKey"),
         ("F-08", "依頼者の追記", "TrackController.Comment", "ticketNo, accessKey, newComment"), ("F-09", "依頼者の添付取得", "TrackController.Download", "ticketNo, accessKey, attachmentId"),
         ("F-10", "ログイン / 登録 / ログアウト", "AccountController", "Email, Password ほか"), ("A-01", "ダッシュボード", "Admin/DashboardController", "―"),
         ("A-02", "チケット一覧", "Admin/TicketsController.Index", "status, type, visibility, 未対応のみ, 検索"), ("A-03", "状態変更", "TicketsController.ChangeStatus / ChangeStatusAsync", "id, to, note"),
         ("A-04", "公開範囲切替", "TicketsController.ChangeVisibility / ChangeVisibilityAsync", "id, to, publicSummary"), ("A-05", "返信・社内メモ", "TicketsController.Comment", "id, body, isInternal"),
         ("A-06", "担当・優先度", "TicketsController.Assign", "id, assigneeId, priority"), ("A-07", "照会キー再発行", "TicketsController.ReissueKey / ReissueAccessKeyAsync", "id"),
         ("A-08", "添付取得(管理)", "TicketsController.Download", "id"), ("A-09", "記事の作成・編集・削除", "ArticlesController.Create/Edit/Save/Delete", "ArticleEditViewModel"),
         ("A-10", "共有 URL 再発行", "ArticlesController.RegenerateToken", "id"), ("A-11", "カテゴリ / タグ", "TaxonomyController", "Category / Tag"), ("A-12", "提供メニュー", "OfferingsController", "ServiceOffering"),
         ("A-13", "実績", "WorksController", "WorkItem"), ("A-14", "スキル", "SkillsController", "Skill"), ("A-15", "サイト設定", "SettingsController", "values(キー→値)"),
         ("A-16", "メンバー", "MembersController.ToggleActive / SetRole", "id, role, grant"), ("A-17", "操作履歴", "AuditController", "action, take")]
S.append({"title": "機能仕様", "sections": [
    sec("機能一覧", [{"table": {"head": ["ID", "機能", "実装", "主な入力"], "widths": ["13mm", "36mm", "", "40mm"], "rows": [list(x) for x in funcs]}}]),
    sec("チケット発行(TicketService.IssueAsync)", [{"ul": ["受付番号の採番(NextTicketNoAsync): Serializable の明示トランザクションで TicketSequences(YearMonth)の LastNumber を +1 し、REQ-{yyyyMM}-{0000} を返す。月ごとに 1 から。",
        "照会キー: 文字集合 23456789ABCDEFGHJKMNPQRSTUVWXYZ(31 文字)から RandomNumberGenerator で 16 文字を作り 4 桁ずつ区切る。保存は SHA-256(16 進小文字)のみ。",
        "状態「受付」・公開範囲「非公開」で保存し、TicketEvents に created を記録。発行元 IP を保存。", "添付は拡張子ホワイトリストと 20MB を検査し、App_Data/attachments に GUID 名で保存して TicketAttachments にメタ情報を記録。",
        "自動投稿よけ(Website 欄)が埋まっていれば保存せず完了画面へ受け流す。レート制限 ticket-submit(IP ごとの固定ウィンドウ)。"]}]),
    sec("照会と依頼者向け表示", [{"ul": ["FindForRequesterAsync: 受付番号で検索し、入力キーを正規化(英数字以外除去・大文字化)してハッシュ化し固定時間比較。", "照会画面は IsInternal=false のコメントと IsVisibleToRequester=true の履歴だけを表示(TrackController.Build)。",
        "追記・添付取得のたびに番号とキーを再検証する(セッションに保存しない)。", "照会失敗時はどちらが違うかを伝えない。レート制限 track-lookup。"]}]),
    sec("状態遷移と公開範囲の変更", [{"table": {"head": ["現在", "変更できる先"], "widths": ["30mm", ""], "rows": [["受付", "内容確認中 / 対応中 / お断り"], ["内容確認中", "対応中 / 返信待ち / お断り"], ["対応中", "返信待ち / 完了 / お断り"],
        ["返信待ち", "対応中 / 完了 / お断り"], ["完了", "クローズ / 対応中"], ["クローズ", "対応中"], ["お断り", "内容確認中"]]}},
        {"p": "AllowedTransitions を管理画面の選択肢とサーバー側検証の両方が参照する。完了・クローズ・お断りで ClosedAt を記録し、対応中へ戻すと解除する。変更は TicketEvents(status、依頼者に表示)と監査ログに残る。公開範囲を非公開以外にするときは PublicSummary 必須(ChangeVisibilityAsync で拒否)、変更は TicketEvents(visibility、依頼者に非表示)と監査ログに残る。"}]),
]})
S.append({"title": "画面仕様", "sections": [
    sec("画面一覧", [{"table": {"head": ["画面 ID", "画面名", "URL", "ビュー"], "widths": ["16mm", "40mm", "54mm", ""], "rows":
        [[a, b, c, v] for (a, b, c), v in zip(pub, ["Home/Index", "Knowledge/Index", "Knowledge/Details", "Knowledge/MembersOnly", "Knowledge/Details(共有)", "Home/Works", "Home/About", "Request/Index",
            "Request/Complete", "Track/Index", "Track/Detail", "Home/Privacy", "Account/Login", "Account/Register", "Account/Denied", "Home/Status", "Home/Error"])]
        + [[a, b, c, v] for (a, b, c), v in zip(adm, ["Admin/Dashboard/Index", "Admin/Tickets/Index", "Admin/Tickets/Details", "Admin/Articles/Index", "Admin/Articles/Edit", "Admin/Taxonomy/Index",
            "Admin/Offerings/Index", "Admin/Works/Index", "Admin/Skills/Index", "Admin/Settings/Index", "Admin/Members/Index", "Admin/Audit/Index"])]}},
        {"p": "共通: Views/Shared/_Layout(公開側)、Areas/Admin/Views/Shared/_AdminLayout(管理)、部分ビュー _ArticleCard、_Flash、_Pager。"}]),
    sec("入力検証", [{"ul": ["検証はサーバー側のみ(DataAnnotations とサービス層)。エラー時はフォームを再描画する。", "依頼フォーム: 件名・相談内容・お名前・メールアドレス必須、個人情報の同意必須、添付は拡張子 18 種(AttachmentStore.AllowedExtensions。設計書の「19 種」はコードと異なる)と 20MB。",
        "登録: メール必須・一意、表示名、パスワード 8 文字以上(記号不要)と確認一致。", "記事: タイトル・本文必須、スラッグは Slugger で正規化(一意)。", "すべての POST に ValidateAntiForgeryToken(トークンなしは 400)。"]}]),
]})
dsecs = [sec("テーブル一覧", [{"p": "DB は ItHubDb(専用インスタンス (localdb)\\ItHub)。EF Core マイグレーション(InitialCreate)で作成し、起動時に自動適用する。下表の 21 テーブルに加え、EF Core の __EFMigrationsHistory がある。日時はすべて UTC で保存し、Article / Ticket / SiteSetting の UpdatedAt は SaveChanges で自動設定する。"},
    {"table": {"head": ["No", "テーブル", "名称", "列数"], "widths": ["10mm", "46mm", "", "14mm"], "rows": [[i, t, TJ[t], len(tables[t]["cols"])] for i, t in enumerate(order, 1)]}}])]
for t in order:
    v = tables[t]
    b = [{"table": {"head": ["列名", "型", "NULL", "キー", "説明"], "widths": ["36mm", "30mm", "12mm", "34mm", ""], "rows": v["cols"]}}]
    if v["ix"]: b.append({"table": {"head": ["種類", "名前", "列"], "widths": ["20mm", "70mm", ""], "rows": [list(x) for x in v["ix"]]}})
    dsecs.append(sec(f"{t}({TJ[t]})", b))
dsecs.append(sec("区分値", [{"table": {"head": ["区分", "値"], "widths": ["34mm", ""], "rows": [["Visibility", "0 公開 / 1 リンク限定 / 2 登録者限定 / 3 非公開"], ["ContentStatus", "0 下書き / 1 公開中 / 2 アーカイブ"],
    ["TicketStatus", "0 受付 / 1 内容確認中 / 2 対応中 / 3 返信待ち / 4 完了 / 5 クローズ / 6 お断り"], ["TicketPriority", "0 低 / 1 中 / 2 高 / 3 緊急"], ["RequestType", "0 相談 / 1 見積 / 2 開発 / 3 調査 / 4 研修 / 9 その他"],
    ["ロール", "Admin / Member"]]}}, {"p": "Tickets から AspNetUsers への外部キー 2 本(AssigneeId、OwnerUserId)は、両方 SET NULL にすると SQL Server が複数のカスケードパスとして拒否するため NO ACTION。利用者は削除せず無効化で運用する。"}]))
dsecs.append(sec("ファイル", [{"table": {"head": ["保存先", "内容"], "widths": ["50mm", ""], "rows": [["App_Data/attachments(Storage:AttachmentPath、コンテンツルート基準)", "添付ファイルの実体。GUID 名で保存し、取得は必ずコントローラーの権限判定を通す。Path.GetFileName でパストラバーサルを防ぐ"]]}}]))
S.append({"title": "データ仕様", "sections": dsecs})
S.append({"title": "外部インターフェース(ルート)", "sections": [
    sec("公開側", [{"table": {"head": ["メソッド", "パス", "処理"], "widths": ["18mm", "62mm", ""], "rows": [["GET", "/", "トップ"], ["GET", "/knowledge", "記事一覧(q, category, tag, sort, page)"], ["GET", "/knowledge/{slug}", "記事本文"],
        ["GET", "/s/{token}", "リンク限定記事"], ["GET", "/home/works, /home/about, /home/privacy", "実績・プロフィール・個人情報"], ["GET", "/home/status/{code}", "ステータス画面"], ["GET", "/home/error", "例外画面(Development 以外)"],
        ["GET/POST", "/request", "依頼フォーム / 発行(レート制限 ticket-submit)"], ["GET", "/request/complete", "受付完了"], ["GET/POST", "/track", "照会入力 / 照会結果(track-lookup)"],
        ["POST", "/track/comment", "依頼者の追記(track-lookup)"], ["POST", "/track/download", "依頼者の添付取得"], ["GET/POST", "/account/login", "ログイン"], ["GET/POST", "/account/register", "メンバー登録"],
        ["POST", "/account/logout", "ログアウト"], ["GET", "/account/denied", "権限がありません"]]}}]),
    sec("管理コンソール(/Admin、AdminOnly)", [{"table": {"head": ["メソッド", "パス", "処理"], "widths": ["18mm", "62mm", ""], "rows": [["GET", "/Admin(/Dashboard)", "ダッシュボード"],
        ["GET", "/Admin/Tickets", "一覧"], ["GET", "/Admin/Tickets/Details/{id}", "詳細"], ["POST", "/Admin/Tickets/ChangeStatus", "状態変更"], ["POST", "/Admin/Tickets/ChangeVisibility", "公開範囲"],
        ["POST", "/Admin/Tickets/Comment", "返信・社内メモ"], ["POST", "/Admin/Tickets/Assign", "担当・優先度"], ["POST", "/Admin/Tickets/ReissueKey", "照会キー再発行"], ["GET", "/Admin/Tickets/Download/{id}", "添付取得"],
        ["GET", "/Admin/Articles", "記事一覧"], ["GET", "/Admin/Articles/Create, /Edit/{id}", "作成・編集"], ["POST", "/Admin/Articles/Save", "保存"], ["POST", "/Admin/Articles/RegenerateToken", "共有 URL 再発行"],
        ["POST", "/Admin/Articles/Delete", "削除"], ["GET", "/Admin/Taxonomy", "カテゴリ / タグ(editCategory, editTag)"], ["POST", "/Admin/Taxonomy/SaveCategory, DeleteCategory, SaveTag, DeleteTag", "保存・削除"],
        ["GET/POST", "/Admin/Offerings, /Save, /Delete", "提供メニュー"], ["GET/POST", "/Admin/Works, /Save, /Delete", "実績"], ["GET/POST", "/Admin/Skills, /Save, /Delete", "スキル"],
        ["GET/POST", "/Admin/Settings, /Save", "サイト設定"], ["GET", "/Admin/Members", "メンバー"], ["POST", "/Admin/Members/ToggleActive, /SetRole", "有効化・ロール"], ["GET", "/Admin/Audit", "操作履歴(action, take=200)"]]}},
        {"p": "外部 API・外部サービスへの接続は無い(メール送信なし、CDN なし)。"}]),
]})
S.append({"title": "処理仕様", "sections": [
    sec("公開範囲の判定(VisibilityPolicy)", [{"code": """ListVisibleTo(viewer)   一覧用(IQueryable の絞り込み)
  管理者   : すべて
  メンバー : Status=公開中 かつ Visibility ∈ {公開, 登録者限定}
  未ログイン: Status=公開中 かつ Visibility=公開
CanView(article, viewer, shareToken)   単体用
  管理者 → 可 / 公開中でない → 不可
  公開 → 可、登録者限定 → メンバーなら可(未ログインは案内画面)、
  リンク限定 → 共有トークンが固定時間比較で一致すれば可、非公開 → 不可"""},
        {"p": "WorkItem・Ticket にも ListVisibleTo を持つ。範囲外は 404。判定はこのクラスだけに置き、コントローラー・ビューには書かない。共有トークンは 32 文字(TokenGenerator.NewShareToken)。"}]),
    sec("Markdown と目次", [{"table": {"head": ["パイプライン", "対象", "設定"], "widths": ["24mm", "36mm", ""], "rows": [["trusted", "管理者の記事", "UseAdvancedExtensions(表・脚注・チェックリスト・見出し ID)+ 自動リンク"],
        ["untrusted", "依頼本文・追記", "DisableHtml + 自動リンク"]]}}, {"p": "目次は描画済み HTML から見出しを抽出する(ExtractToc、コードブロック内は除外)。外部リンクに target=_blank rel=noopener noreferrer を付ける。Excerpt で要約を作る。"}]),
    sec("その他の処理", [{"ul": ["スラッグ(Slugger.ToSlug): 半角英小文字・数字・ハイフンに正規化、最大 80 文字。日本語のみでも空にしない。", "表示書式(Fmt): UTC をサーバーのローカル時刻で yyyy/MM/dd(HH:mm)、相対時刻、容量。",
        "閲覧数: 本文表示時に直接 UPDATE で加算(UpdatedAt を動かさない)。", "初期データ(DbSeeder): 各投入は既に 1 件でもあればスキップ。サンプル依頼は IssueAsync で発行し、許可された遷移をたどって目的の状態にし、2 件は要約付きで公開にする。"]}]),
]})
S.append({"title": "非機能", "sections": [
    sec("セキュリティ", [{"table": {"head": ["観点", "実装"], "widths": ["30mm", ""], "rows": [["認証", "Identity + Cookie(ithub.auth、HttpOnly、SameSite=Lax、8 時間スライド)。パスワード 8 文字以上・記号不要、10 回失敗でロックアウト"],
        ["認可", "AdminControllerBase に [Area(\"Admin\")][Authorize(Policy=\"AdminOnly\")] を付け全管理コントローラーが継承"], ["CSRF", "全 POST に ValidateAntiForgeryToken"],
        ["連投制限", "ticket-submit 5 回 / 10 分、track-lookup 20 回 / 10 分(IP ごとの固定ウィンドウ、超過は 429)"], ["XSS", "Razor の標準エスケープ。HtmlEncoder は全 Unicode 許可(日本語を数値参照にしない)。外部入力の Markdown は生 HTML 禁止"],
        ["秘匿値", "照会キーは SHA-256 のみ保存。照会キー・共有トークンは固定時間比較"], ["情報の伏せ方", "権限外は 404、照会失敗の理由を伝えない、ログイン失敗の理由を伝えない"],
        ["ヘッダー", "X-Content-Type-Options: nosniff、Referrer-Policy: strict-origin-when-cross-origin、X-Frame-Options: SAMEORIGIN"], ["HTTPS", "Development 以外で UseHttpsRedirection と HSTS"],
        ["戻り先", "ログイン後の戻り先は Url.IsLocalUrl で検証"], ["監査", "公開範囲変更、権限操作、キー再発行、記事削除を AuditLogs に記録"]]}}]),
    sec("エラー処理・ログ・性能", [{"ul": ["Development は開発者例外ページ、それ以外は /home/error。404・429 などは /home/status/{code}。", "ログは ASP.NET Core 標準(既定 Information、EF のコマンドは Warning)。",
        "コマンドタイムアウト 60 秒。EnableRetryOnFailure は採番の明示トランザクションと併用できないため使わない。", "単一ノード前提(採番とレート制限はプロセス内)。"]}]),
]})
S.append({"title": "設定", "sections": [sec("appsettings.json", [{"table": {"head": ["キー", "既定値", "説明"], "widths": ["50mm", "52mm", ""], "rows": [
    ["ConnectionStrings:Default", "Server=(localdb)\\ItHub;Database=ItHubDb;Trusted_Connection=True;MultipleActiveResultSets=true;TrustServerCertificate=True", "接続文字列(Windows 認証)"],
    ["Seed:AdminEmail / AdminDisplayName", "admin@localhost / サイト管理者", "初期管理者(初回のみ)"], ["Seed:AdminPassword", "(本書では伏せる)", "初期管理者のパスワード"],
    ["Seed:MemberEmail / MemberDisplayName", "member@localhost / テストメンバー", "初期メンバー"], ["Seed:MemberPassword", "(本書では伏せる)", "初期メンバーのパスワード"],
    ["Storage:AttachmentPath", "App_Data/attachments", "添付の保存先"], ["RateLimits:TicketSubmitPerWindow", "5", "依頼フォームの上限"], ["RateLimits:TrackLookupPerWindow", "20", "照会の上限"],
    ["RateLimits:WindowMinutes", "10", "ウィンドウ(分)"], ["Logging:LogLevel", "Default=Information ほか", "ログレベル"], ["AllowedHosts", "*", "許可ホスト"]]}},
    {"p": "launchSettings.json は ItHub.Web(https 7285 / http 5285、Development)。表示文言は DB の SiteSettings(サイト設定画面)で管理する。"}])]})
S.append({"title": "ビルド・配置・運用", "sections": [
    sec("スクリプト", [{"table": {"head": ["ファイル", "内容"], "widths": ["30mm", ""], "rows": [["start.cmd", "インスタンス確認・作成 → dotnet build → ブラウザーを開いて dotnet run --urls http://localhost:5285"],
        ["test.cmd", "インスタンスを起動して dotnet test"], ["reset-db.cmd", "確認(Y/N)後に dotnet ef database drop -f(dotnet-ef ツールが必要)"], ["stop-db.cmd", "sqllocaldb stop ItHub"]]}}]),
    sec("IaaS 配置の方針(設計書による)", [{"ul": ["VM 1 台にリバースプロキシ(HTTPS 終端)・ItHub.Web(Production、サービス常駐)・SQL Server Express / Standard を同居。", "初期パスワードは環境変数やユーザーシークレットへ移し初回ログイン後に変更。",
        "DB と App_Data/attachments を日次バックアップ。", "サンプルの記事・実績・依頼を削除または差し替え、連絡先を実在のものにする。", "管理画面は IP 制限や別ポートでの提供も検討。"]}]),
]})
S.append({"title": "テスト", "sections": [sec("テストの構成", [{"p": "tests/ItHub.Tests(xUnit)に 110 件(Fact 74、Theory 8 の InlineData 36)。単体テストは SQLite インメモリ、統合テストは WebApplicationFactory で ItHubDb_Test を使い、連投制限は上限だけ引き上げる。"},
    {"table": {"head": ["テストファイル", "件数", "内容"], "widths": ["46mm", "12mm", ""], "rows": [["VisibilityPolicyTests", "14", "未ログイン / メンバー / 管理者 × 4 段階の絞り込みと閲覧可否、下書き、共有トークン"],
        ["TicketServiceTests", "26", "月次採番のリセットと連番、重複なし、発行直後は非公開+受付、キーのハッシュ保存・正規化・再発行、状態遷移、公開時の要約必須"],
        ["SupportingServiceTests", "40", "トークン生成、スラッグ、Markdown の生 HTML 抑止・目次、書式、添付判定"], ["AccessControlTests", "14", "公開ページ 200、非公開 404、登録者限定の案内、一覧の絞り込み、共有 URL、管理画面のリダイレクト・拒否、個人情報非表示"],
        ["TicketFlowTests", "9", "発行 → 表示 → 照会、キー誤り、社内メモ非表示、必須と同意、CSRF 400、自動投稿よけ"], ["AdminOperationTests", "6", "メンバーの閲覧範囲、公開範囲切替の反映、要約なしの拒否、監査ログ"], ["UnitTest1", "1", "(雛形)"]]}},
    {"p": "件数は [Fact]・[InlineData] を数えて README・設計書の 110 件と一致することを確認した。本書作成時にテストは実行していない。"}])]})
S.append({"title": "制約事項・既知の課題", "sections": [sec("制約事項", [{"ul": ["メール送信は未実装。", "全文検索は LIKE。", "クライアント側検証なし。", "利用者の削除機能なし(無効化で運用)。", "依頼フォームの添付は 1 件のみ、記事への画像アップロード UI なし。", "日本語のみ、単一ノード前提。",
    "初期パスワードが appsettings.json に平文で記載されている(公開前に変更が必要)。"]}]),
    sec("本書作成時の確認事項", [{"ul": ["受付完了画面と照会結果画面は、チケット発行または照会キーの再発行(状態を変える操作)が必要なため撮影していない。", "Home/Error は Development 環境では表示されないため撮影していない。",
        "reset-db.cmd は dotnet ef(dotnet-ef ツール)を使うため、ツールが未導入の環境では動かない。"]}])]})
srcf = [("Program.cs", "DB・Identity・Cookie・ポリシー・サービス登録、HtmlEncoder、レート制限、ヘッダー、ルート、起動時シード"), ("Models/*.cs", "AppUser、記事・カテゴリ・タグ・提供メニュー・実績・スキル・設定・監査、チケット関連、列挙体、日本語表示名"),
    ("Data/AppDbContext.cs", "マッピング・索引・外部キー・UpdatedAt 自動設定"), ("Data/DbSeeder.cs", "マイグレーション適用と初期データ"), ("Services/VisibilityPolicy.cs", "公開範囲の判定"), ("Services/ViewerContext.cs", "閲覧者の権限"),
    ("Services/TicketService.cs", "採番・発行・照会・状態遷移・公開範囲・キー再発行"), ("Services/TokenGenerator.cs", "共有トークン・照会キー・ハッシュ・検証"), ("Services/MarkdownService.cs", "Markdown 描画・目次・要約"),
    ("Services/AttachmentStore.cs", "添付の判定と保存"), ("Services/SiteSettingsService.cs", "表示文言"), ("Services/AuditService.cs", "監査ログ"), ("Services/Slugger.cs, Fmt.cs", "スラッグ・表示書式"),
    ("Controllers/HomeController.cs", "PublicControllerBase とトップ・実績・プロフィール・個人情報・ステータス・エラー"), ("Controllers/KnowledgeController.cs", "記事一覧・本文・共有リンク"), ("Controllers/RequestController.cs", "依頼フォーム・完了"),
    ("Controllers/TrackController.cs", "照会・追記・添付取得"), ("Controllers/AccountController.cs", "ログイン・登録・ログアウト・権限なし"), ("Areas/Admin/Controllers/*.cs", "管理コンソール(基底・ダッシュボード・チケット・記事・分類/提供/実績/スキル・設定/メンバー/監査)"),
    ("Views/, Areas/Admin/Views/, ViewModels/", "画面と入出力モデル"), ("wwwroot/css/site.css, js/site.js", "デザイン(ダーク/ライト)、テーマ切替・コピー等")]
S.append({"title": "ソースファイル一覧", "appendix": True, "sections": [sec("ファイルと役割(src/ItHub.Web 配下)", [{"table": {"head": ["ファイル", "役割"], "widths": ["70mm", ""], "rows": [list(x) for x in srcf]}}])]})
json.dump(ss, open(os.path.join(OUT, "システム仕様書.json"), "w", encoding="utf-8"), ensure_ascii=False, indent=1)
print("tables", len(tables), [(t, c[0]) for t, v in tables.items() for c in v["cols"] if not c[4]])
