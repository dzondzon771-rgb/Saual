using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;

namespace Saual.Pages;

public class HomeModel(SurveyStore store) : PageModel
{
    public List<Summary> Items { get; private set; } = [];

    public void OnGet()
    {
        Items = store.All().Where(s => s.State == SurveyState.Live).ToList();
    }
}
