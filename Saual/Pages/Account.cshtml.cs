using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;

namespace Saual.Pages;

public class AccountModel(AccountStore accounts) : PageModel
{
    public bool Register => RouteData.Values["mode"] as string == "sign-up";
    private bool ValidRoute => Register || RouteData.Values["mode"] as string == "login";
    [BindProperty] public string FullName { get; set; } = "";
    [BindProperty] public string Email { get; set; } = "";
    [BindProperty] public string Role { get; set; } = "student";
    public string? Error { get; private set; }

    public IActionResult OnGet()
    {
        if (!ValidRoute) return NotFound();
        return User.Identity?.IsAuthenticated == true ? RedirectToPage("/Index") : Page();
    }

    public async Task<IActionResult> OnPostAsync(string? password, string? confirm, string? returnUrl)
    {
        if (!ValidRoute) return NotFound();
        try
        {
            Account user;
            if (Register)
            {
                if (password != confirm) throw new RuleException("Құпиясөздер сәйкес келмейді.");
                user = accounts.Register(FullName ?? "", Email ?? "", password ?? "", Role);
            }
            else
            {
                user = accounts.Authenticate(Email ?? "", password ?? "")
                    ?? throw new RuleException("Кіру мүмкін болмады. Пошта мен құпиясөзді тексеріңіз немесе әкімшіге хабарласыңыз.");
            }
            await user.SignIn(HttpContext);
            return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToPage("/Index");
        }
        catch (RuleException error)
        {
            Error = error.Message;
            return Page();
        }
    }
}
