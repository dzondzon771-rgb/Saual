using System.Security.Claims;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;

namespace Saual.Pages;

public class EditorModel(SurveyStore store) : PageModel
{
    public Survey? Original {get;private set;}
    public FormData Form {get;private set;} = new("","","survey",[new("",Kind.Single,true,["",""])]);
    public string? Error {get;private set;}

    public IActionResult OnGet(string? id)
    {
        if (id==null) return Page();
        Original=store.Find(id,User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "!");
        if (Original==null) return NotFound();
        if (Original.Total>0)
        {
            TempData["Alert"]="Сұрақтарды өзгерту үшін сауалнаманың көшірмесін жасаңыз.";
            return RedirectToPage("/Report",new{id});
        }
        Form=Original.Form;
        return Page();
    }

    public IActionResult OnPost(string? id,int revision,string? payload,bool publish)
    {
        Original=id==null?null:store.Find(id,User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "!");
        try
        {
            var input=JsonSerializer.Deserialize<FormData>(payload??"{}", new JsonSerializerOptions(JsonSerializerDefaults.Web));
            if (input is {Questions.Length: >0} && input.Questions.All(q=>q!=null && q.Choices!=null) &&
                input.Theme!=null && Labels.Themes.ContainsKey(input.Theme))
                Form=input;
            var key=store.Save(id,revision,input,publish,User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "!");
            TempData["Notice"]=publish ? "Сауалнама жарияланды. Енді жауап жинауға болады." : "Сауалнама сақталды.";
            return RedirectToPage("/Report",new {id=key});
        }
        catch (RuleException e) { Error=e.Message; }
        catch (JsonException) { Error="Деректерді тексеріңіз."; }
        if (id!=null && (Original==null || Original.Revision!=revision || Original.Total>0))
        {
            TempData["Alert"]=Error;
            return RedirectToPage("/Index");
        }
        return Page();
    }
}
