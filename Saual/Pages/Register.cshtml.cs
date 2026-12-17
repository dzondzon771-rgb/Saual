using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;
namespace Saual.Pages;
public class RegisterModel(AccountStore accounts):PageModel
{
    public string? ReturnUrl{get;private set;}
    public string Login{get;private set;}="";
    public string Name{get;private set;}="";
    public string? Error{get;private set;}
    public void OnGet(string? returnUrl)=>ReturnUrl=returnUrl;
    public async Task<IActionResult> OnPostAsync(string? login,string? name,string? password,string? confirm,string? returnUrl)
    {
        ReturnUrl=returnUrl;Login=login??"";Name=name??"";
        try
        {
            if(password!=confirm)throw new RuleException("Құпиясөздер сәйкес емес.");
            var a=accounts.Register(login,name,password);
            await LoginModel.SignInAccount(HttpContext,a);
            return Url.IsLocalUrl(returnUrl)?LocalRedirect(returnUrl!):RedirectToPage("/Index");
        }
        catch(RuleException e){Error=e.Message;return Page();}
    }
}