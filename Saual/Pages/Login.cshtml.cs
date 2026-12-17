using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;

namespace Saual.Pages;

public class LoginModel(AdminAccess access) : PageModel
{
    public string? Error { get; private set; }
    public bool PasswordSet { get; private set; }
    public bool SetupAllowed => !PasswordSet && access.CanSetPassword(HttpContext);
    public bool RequiresCode => access.RequiresCode;

    public IActionResult OnGet()
    {
        if (User.IsInRole("admin")) return RedirectToPage("/Users");
        PasswordSet = access.IsSet;
        return Page();
    }

    public async Task<IActionResult> OnPostAsync([FromForm] string? password, [FromForm] string? confirm,
        [FromForm] string? code, [FromForm] bool setup)
    {
        try
        {
            if (setup)
                access.SetPassword(HttpContext, code ?? "", password ?? "", confirm ?? "");
            else if (!access.Authenticate(password ?? ""))
                throw new RuleException("Құпиясөз дұрыс емес.");
        }
        catch (RuleException error)
        {
            await Task.Delay(700);
            Error = error.Message;
            PasswordSet = access.IsSet;
            return Page();
        }
        await access.Admin.SignIn(HttpContext);
        return RedirectToPage("/Users");
    }

    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync();
        return RedirectToPage("/Home");
    }
}
