using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;
namespace Saual.Pages;

[Authorize(Policy="PlatformAdmin")]
public class SuperAdminModel(AccountStore accounts,SurveyStore surveys):PageModel
{
    public List<AccountSummary> Accounts{get;private set;}=[];
    public List<Summary> Surveys{get;private set;}=[];
    public bool IsOwner=>User.IsInRole("SuperAdmin");
    public string CurrentId=>User.FindFirstValue(ClaimTypes.NameIdentifier)??"";
    public void OnGet(){Accounts=accounts.List();Surveys=surveys.All();}
    public IActionResult OnPostAccount(string id,string command,bool confirm=false)
    {
        if(command=="delete" && !confirm){TempData["Alert"]="Жоюды растаңыз.";return RedirectToPage();}
        try{accounts.Manage(CurrentId,id,command);TempData["Notice"]="Аккаунт жаңартылды.";}
        catch(RuleException e){TempData["Alert"]=e.Message;}
        return RedirectToPage();
    }
    public IActionResult OnPostSurvey(string id,string command,int revision,int total,bool confirm=false)
    {
        if(command is not ("open" or "close" or "delete"))return BadRequest();
        if(command=="delete" && !confirm){TempData["Alert"]="Жоюды растаңыз.";return RedirectToPage();}
        try{surveys.Manage(id,revision,command,total);TempData["Notice"]="Сауалнама жаңартылды.";}
        catch(RuleException e){TempData["Alert"]=e.Message;}
        return RedirectToPage();
    }
}