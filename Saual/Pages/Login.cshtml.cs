using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
namespace Saual.Pages;
public class LoginModel(AccountStore accounts):PageModel
{
    public bool Failed{get;private set;}
    public string Login{get;private set;}="";
    public string? ReturnUrl{get;private set;}
    public void OnGet(string? returnUrl)=>ReturnUrl=returnUrl;
    public async Task<IActionResult> OnPostAsync(string? login,string? password,string? returnUrl)
    {
        Login=login??"";ReturnUrl=returnUrl;
        var a=accounts.Authenticate(login,password);
        if(a==null){await Task.Delay(400);Failed=true;return Page();}
        await SignInAccount(HttpContext,a);
        return Url.IsLocalUrl(returnUrl)?LocalRedirect(returnUrl!):RedirectToPage(a.Role is "Admin" or "SuperAdmin"?"/SuperAdmin":"/Index");
    }
    internal static Task SignInAccount(HttpContext ctx,Account a)
    {
        var id=new ClaimsIdentity(new[]{new Claim(ClaimTypes.NameIdentifier,a.Id),new Claim(ClaimTypes.Name,a.DisplayName),new Claim(ClaimTypes.Role,a.Role)},CookieAuthenticationDefaults.AuthenticationScheme);
        return ctx.SignInAsync(new ClaimsPrincipal(id),new AuthenticationProperties{IsPersistent=true});
    }
    public async Task<IActionResult> OnPostLogoutAsync(){await HttpContext.SignOutAsync();return RedirectToPage("/Home");}
}
