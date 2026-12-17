using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;

namespace Saual.Pages;

public class AnswerModel(SurveyStore store) : PageModel
{
    public Survey Survey {get;private set;} = null!;
    public Guid Token {get;private set;} = Guid.NewGuid();
    public string? Error {get;private set;}
    public bool Done {get;private set;}
    public bool Preview {get;private set;}
    public Answer[] Input {get;private set;}=[];

    public IActionResult OnGet(string id, bool preview)
    {
        Preview = preview && User.Identity?.IsAuthenticated == true;
        var s = Preview ? store.Find(id) : store.PublicForm(id);
        if (s==null) return NotFound();
        Survey=s;
        Done=TempData["Done"] as string==id;
        return Page();
    }
    public IActionResult OnPost(string id,int revision,Guid token)
    {
        var s=store.PublicForm(id);
        if (s==null || s.State==SurveyState.Draft) return NotFound();
        Survey=s;
        Input=s.Form.Questions.Select((q,i)=>{
            var values=Request.Form[$"answer{i}"];
            return q.IsWritten ? Answer.Written(values.ToString().Trim()) :
                Answer.Choice(values.Select(v=>int.TryParse(v,out int p)?p:-1).ToArray());
        }).ToArray();
        try
        {
            store.Submit(id,revision,token,Input);
            TempData["Done"]=id;
            return RedirectToPage("/Answer",new{id});
        }
        catch (RuleException e)
        {
            if (revision!=s.Revision) Input=[];
            Error=e.Message;
            return Page();
        }
    }
}
