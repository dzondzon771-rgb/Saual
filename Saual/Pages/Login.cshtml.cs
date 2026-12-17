using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;

namespace Saual.Pages;

public class LoginModel(IConfiguration configuration) : PageModel
{
    public bool Failed {get;private set;}
    public bool PasswordSet => !string.IsNullOrWhiteSpace(configuration["SAUAL_ADMIN_PASSWORD"]);
    public bool LocalAccess => !PasswordSet && Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]"
        && HttpContext.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote)
        && HttpContext.Connection.LocalIpAddress is { } local && IPAddress.IsLoopback(local)
        && !Request.Headers.ContainsKey("X-Forwarded-For") && !Request.Headers.ContainsKey("Forwarded");

    public async Task<IActionResult> OnPostAsync(string? password,string? returnUrl)
    {
        var key = configuration["SAUAL_ADMIN_PASSWORD"];
        if (!LocalAccess && (!PasswordSet || !CryptographicOperations.FixedTimeEquals(
            Encoding.UTF8.GetBytes(key!), Encoding.UTF8.GetBytes(password ?? ""))))
        {
            await Task.Delay(700);
            Failed = true;
            return Page();
        }
        await new Account("admin","Әкімші","","admin").SignIn(HttpContext);
        return Url.IsLocalUrl(returnUrl) ? LocalRedirect(returnUrl) : RedirectToPage("/Index");
    }
    public async Task<IActionResult> OnPostLogoutAsync()
    {
        await HttpContext.SignOutAsync();
        return RedirectToPage("/Home");
    }
}
