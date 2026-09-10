using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Threading.RateLimiting;
using ItHub.Web.Data;
using ItHub.Web.Models;
using ItHub.Web.Services;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

// ---- データベース -------------------------------------------------------
// このアプリ専用の LocalDB インスタンス (localdb)\ItHub を使う。
// 接続文字列は appsettings.json の ConnectionStrings:Default で差し替えられる。
var connectionString = builder.Configuration.GetConnectionString("Default")
    ?? throw new InvalidOperationException("接続文字列 ConnectionStrings:Default が設定されていません。");

builder.Services.AddDbContext<AppDbContext>(o => o.UseSqlServer(connectionString, sql =>
{
    sql.CommandTimeout(60);
    // 明示トランザクションで採番しているため、接続の自動リトライ(EnableRetryOnFailure)は使わない。
}));

// ---- 認証 ---------------------------------------------------------------
builder.Services.AddIdentity<AppUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 8;
        o.Password.RequireNonAlphanumeric = false;
        o.User.RequireUniqueEmail = true;
        o.SignIn.RequireConfirmedAccount = false;
        o.Lockout.MaxFailedAccessAttempts = 10;
    })
    .AddEntityFrameworkStores<AppDbContext>()
    .AddDefaultTokenProviders();

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/account/login";
    o.LogoutPath = "/account/logout";
    o.AccessDeniedPath = "/account/denied";
    o.ExpireTimeSpan = TimeSpan.FromHours(8);
    o.SlidingExpiration = true;
    o.Cookie.Name = "ithub.auth";
    o.Cookie.HttpOnly = true;
    o.Cookie.SameSite = SameSiteMode.Lax;
});

builder.Services.AddAuthorization(o =>
    o.AddPolicy("AdminOnly", p => p.RequireRole(Roles.Admin)));

// ---- アプリケーションサービス -------------------------------------------
builder.Services.AddScoped<AuditService>();
builder.Services.AddScoped<TicketService>();
builder.Services.AddScoped<SiteSettingsService>();
builder.Services.AddSingleton<MarkdownService>();
builder.Services.AddScoped<AttachmentStore>();
builder.Services.AddHttpContextAccessor();

builder.Services.AddControllersWithViews();

// 既定の HtmlEncoder は ASCII 以外を &#xNNNN; に変換してしまう。
// 日本語がそのまま出力されるよう、全 Unicode を許可したエンコーダーに差し替える。
// (< > & " ' のエスケープは従来どおり行われる)
builder.Services.AddSingleton(HtmlEncoder.Create(UnicodeRanges.All));

// 公開フォームの連投を抑える(IaaS公開時にそのまま効く)。
// 上限は appsettings の RateLimits で調整できる(自動テストでは緩めて使う)。
var submitLimit = builder.Configuration.GetValue("RateLimits:TicketSubmitPerWindow", 5);
var lookupLimit = builder.Configuration.GetValue("RateLimits:TrackLookupPerWindow", 20);
var limitWindow = TimeSpan.FromMinutes(builder.Configuration.GetValue("RateLimits:WindowMinutes", 10));

builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.AddPolicy("ticket-submit", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = submitLimit, Window = limitWindow }));
    o.AddPolicy("track-lookup", ctx => RateLimitPartition.GetFixedWindowLimiter(
        ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
        _ => new FixedWindowRateLimiterOptions { PermitLimit = lookupLimit, Window = limitWindow }));
});

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}
else
{
    app.UseExceptionHandler("/home/error");
    app.UseHsts();
}

// IaaS公開を見据えた基本のレスポンスヘッダー
app.Use(async (ctx, next) =>
{
    ctx.Response.Headers["X-Content-Type-Options"] = "nosniff";
    ctx.Response.Headers["Referrer-Policy"] = "strict-origin-when-cross-origin";
    ctx.Response.Headers["X-Frame-Options"] = "SAMEORIGIN";
    await next();
});

app.UseStatusCodePagesWithReExecute("/home/status/{0}");

// ローカル検証では開発用証明書の信頼設定を求めずに http で確認できるようにする。
// IaaS へ載せる際は Development 以外で動かすため、HTTPS へのリダイレクトが有効になる。
if (!app.Environment.IsDevelopment()) app.UseHttpsRedirection();

app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();

app.MapControllerRoute("areas", "{area:exists}/{controller=Dashboard}/{action=Index}/{id?}");
app.MapControllerRoute("knowledge-detail", "knowledge/{slug}", new { controller = "Knowledge", action = "Details" });
app.MapControllerRoute("shared-link", "s/{token}", new { controller = "Knowledge", action = "Shared" });
app.MapControllerRoute("default", "{controller=Home}/{action=Index}/{id?}");

// 初回起動時にマイグレーション適用と初期データ投入を行う(ローカル検証を1コマンドで済ませるため)
await using (var scope = app.Services.CreateAsyncScope())
{
    await DbSeeder.InitializeAsync(scope.ServiceProvider, app.Configuration);
}

app.Run();

/// <summary>統合テストから WebApplicationFactory で参照するためのマーカー。</summary>
public partial class Program;
