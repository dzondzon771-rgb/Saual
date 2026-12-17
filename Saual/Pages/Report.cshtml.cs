using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;
using Saual.Services;

namespace Saual.Pages;

public class ReportModel(SurveyStore store) : PageModel
{
    public List<Summary> Items { get; private set; }=[];
    public Survey? Survey {get;private set;}
    public List<Submission> Rows {get;private set;}=[];
    public Result[] Results {get;private set;}=[];

    public IActionResult OnGet(string? id)
    {
        Items=store.All();
        id??=Items.FirstOrDefault()?.Id;
        if (id==null) return Page();
        if (store.Results(id) is not {} data) return NotFound();
        Survey=data.Survey;
        Rows=data.Rows;
        Results=Statistics.Calculate(Survey,Rows);
        return Page();
    }
    public IActionResult OnGetCount(string id)
    {
        var version = store.ResponseCount(id);
        return version is { } v ? new JsonResult(new { v.Total, v.Revision }) : NotFound();
    }
    public IActionResult OnGetCsv(string id,bool details)
    {
        if (store.Results(id) is not {} data) return NotFound();
        var file=details?"answers":"report";
        return File(CsvExport.Write(data.Survey,data.Rows,details),"text/csv; charset=utf-8",$"Saual-{file}-{id[..8]}.csv");
    }
}
