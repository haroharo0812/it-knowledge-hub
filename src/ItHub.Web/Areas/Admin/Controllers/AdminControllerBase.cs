using ItHub.Web.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace ItHub.Web.Areas.Admin.Controllers;

/// <summary>管理エリア共通。Admin ロールでのみ到達できる。</summary>
[Area("Admin")]
[Authorize(Policy = "AdminOnly")]
public abstract class AdminControllerBase : Controller
{
    /// <summary>監査ログに残す操作者名。</summary>
    protected string ActorName => User.Identity?.Name ?? "unknown";

    protected void Flash(string message, string kind = "success")
    {
        TempData["Flash"] = message;
        TempData["FlashKind"] = kind;
    }

    protected static IEnumerable<Visibility> AllVisibilities =>
        Enum.GetValues<Visibility>();
}
