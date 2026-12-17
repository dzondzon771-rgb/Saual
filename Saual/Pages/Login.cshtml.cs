using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Saual.Pages;

public class LoginModel(IConfiguration configuration) : PageModel
{
    public bool Failed {get;private set;}
    public async Task<IActionResult> OnPostAsync(string? password,string? returnUrl)
    {
        var key=configuration["SAUAL_ADMIN_PASSWORD"];
        if (string.IsNullOrWhiteSpace(key)) return RedirectToPage("/Index");
        if (!CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(key),Encoding.UTF8.GetBytes(password??"")))
        {
            await Task.Delay(700);
            Failed=true;
            return Page();
        }
        var identity=new ClaimsIdentity([new Claim(ClaimTypes.Name,"Admin")],CookieAuthenticationDefaults.AuthenticationScheme);
        await HttpContext.SignInAsync(new ClaimsPrincipal(identity));
        return !string.IsNullOrEmpty(returnUrl) && Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToPage("/Index");
    }
    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync();
        return RedirectToPage("/Login");
    }
}
