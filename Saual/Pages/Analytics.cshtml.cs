using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;

namespace Saual.Pages;

public class AnalyticsModel(SurveyStore store) : PageModel
{
    public List<Summary> Items {get;private set;}=[];
    public List<Daily> Trend {get;private set;}=[];
    public int Days {get;private set;}
    public string? Selected {get;private set;}

    public IActionResult OnGet(int days,string? survey)
    {
        Days=days is 14 or 30 ? days:7;
        if (string.IsNullOrWhiteSpace(survey)) survey=null;
        Items=store.All(User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "!");
        if (survey!=null && !Items.Any(item=>item.Id==survey)) return NotFound();
        Selected=survey;
        Trend=store.Timeline(Days,survey,User.FindFirstValue(ClaimTypes.NameIdentifier) ?? "!");
        return Page();
    }
}
