using ItHub.Web.Models;
using ItHub.Web.ViewModels;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;

namespace ItHub.Web.Controllers;

/// <summary>ログインとメンバー登録。登録者限定コンテンツの入口になる。</summary>
[Route("account/[action]")]
public class AccountController(
    SignInManager<AppUser> signInManager,
    UserManager<AppUser> userManager,
    ILogger<AccountController> logger) : PublicControllerBase
{
    [HttpGet]
    public IActionResult Login(string? returnUrl)
    {
        ViewData["Title"] = "ログイン";
        ViewData["NoIndex"] = true;
        return View(new LoginViewModel { ReturnUrl = returnUrl });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Login(LoginViewModel vm)
    {
        ViewData["Title"] = "ログイン";
        ViewData["NoIndex"] = true;
        if (!ModelState.IsValid) return View(vm);

        var user = await userManager.FindByEmailAsync(vm.Email);
        if (user is { IsActive: false })
        {
            ModelState.AddModelError(string.Empty, "このアカウントは現在ご利用いただけません。");
            return View(vm);
        }

        var result = await signInManager.PasswordSignInAsync(
            vm.Email, vm.Password, vm.RememberMe, lockoutOnFailure: true);

        if (result.Succeeded)
        {
            if (user is not null)
            {
                user.LastLoginAt = DateTime.UtcNow;
                await userManager.UpdateAsync(user);
            }
            logger.LogInformation("{Email} がログインしました", vm.Email);
            return SafeRedirect(vm.ReturnUrl);
        }

        ModelState.AddModelError(string.Empty, result.IsLockedOut
            ? "試行回数が多いため、しばらくしてからお試しください。"
            : "メールアドレスまたはパスワードが正しくありません。");
        return View(vm);
    }

    [HttpGet]
    public IActionResult Register()
    {
        ViewData["Title"] = "メンバー登録";
        ViewData["NoIndex"] = true;
        return View(new RegisterViewModel());
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Register(RegisterViewModel vm)
    {
        ViewData["Title"] = "メンバー登録";
        ViewData["NoIndex"] = true;
        if (!ModelState.IsValid) return View(vm);

        var user = new AppUser
        {
            UserName = vm.Email,
            Email = vm.Email,
            DisplayName = vm.DisplayName.Trim(),
            Company = vm.Company?.Trim(),
            EmailConfirmed = true,
        };

        var result = await userManager.CreateAsync(user, vm.Password);
        if (!result.Succeeded)
        {
            foreach (var e in result.Errors) ModelState.AddModelError(string.Empty, Translate(e));
            return View(vm);
        }

        await userManager.AddToRoleAsync(user, Roles.Member);
        await signInManager.SignInAsync(user, isPersistent: false);
        Flash("メンバー登録が完了しました。登録者限定のコンテンツをご覧いただけます。");
        return RedirectToAction("Index", "Knowledge");
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await signInManager.SignOutAsync();
        Flash("ログアウトしました。");
        return RedirectToAction("Index", "Home");
    }

    [HttpGet]
    public IActionResult Denied()
    {
        ViewData["Title"] = "権限がありません";
        ViewData["NoIndex"] = true;
        return View();
    }

    /// <summary>外部サイトへ飛ばされないよう、戻り先はローカルURLに限定する。</summary>
    private IActionResult SafeRedirect(string? returnUrl) =>
        !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl)
            ? Redirect(returnUrl)
            : RedirectToAction("Index", "Home");

    private static string Translate(IdentityError e) => e.Code switch
    {
        "DuplicateUserName" or "DuplicateEmail" => "このメールアドレスは既に登録されています。",
        "PasswordTooShort" => "パスワードが短すぎます。8文字以上にしてください。",
        "PasswordRequiresDigit" => "パスワードに数字を1文字以上含めてください。",
        "PasswordRequiresLower" => "パスワードに英小文字を1文字以上含めてください。",
        "PasswordRequiresUpper" => "パスワードに英大文字を1文字以上含めてください。",
        _ => e.Description,
    };
}
