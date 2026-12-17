using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;

namespace Saual.Pages;

public class CatalogModel(SurveyStore store) : PageModel
{
    public List<CatalogItem> Items { get; private set; } = [];

    public void OnGet()
    {
        Items = store.Catalog();
    }
}
