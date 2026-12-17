using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;

namespace Saual.Pages;

public class IndexModel(SurveyStore store) : PageModel
{
    public List<Summary> Items {get;private set;} = [];

    public void OnGet()
    {
        Items = store.All(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "!");
    }

    public IActionResult OnPostManage(string id, int revision, string command, int total, bool back)
    {
        try
        {
            var changedId = store.Manage(id??"",revision,command,total,User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "!");
            if (command=="copy") return RedirectToPage("/Editor",new {id=changedId});
            TempData["Notice"]=command switch {
                "delete"=>"Сауалнама жойылды.", "open"=>"Жауап қабылдау басталды.",
                _=>"Жауап қабылдау тоқтатылды."
            };
            if (back && command!="delete") return RedirectToPage("/Report",new { id });
        }
        catch(RuleException e){ TempData["Alert"]=e.Message; }
        return RedirectToPage("/Index");
    }
}
