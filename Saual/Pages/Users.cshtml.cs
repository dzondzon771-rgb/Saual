using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Saual.Data;
using Saual.Domain;

namespace Saual.Pages;

[Authorize(Roles="admin")]
public class UsersModel(MemberDirectory directory) : PageModel
{
    public DirectoryPage Directory { get; private set; } = null!;
    [BindProperty(SupportsGet=true)] public string? Search { get; set; }
    [BindProperty(SupportsGet=true)] public string? Role { get; set; }
    [BindProperty(SupportsGet=true)] public string? Status { get; set; }
    [BindProperty(SupportsGet=true)] public int P { get; set; } = 1;

    public void OnGet()
    {
        Search = Search?.Trim() ?? "";
        if (Search.Length > 254) Search = Search[..254];
        if (Role is not ("student" or "teacher")) Role = "";
        if (Status is not ("active" or "blocked")) Status = "";
        Directory = directory.List(Search, Role, Status, P);
    }

    public IActionResult OnPost(string? id, int? revision, string? newRole, string? newStatus)
    {
        if (!Guid.TryParseExact(id,"N",out _) || revision == null || newRole == null || newStatus == null)
            return BadRequest();
        try
        {
            TempData["Notice"] = directory.Update(id, revision.Value, newRole, newStatus)
                ? "Өзгерістер сақталды." : "Өзгеріс жоқ.";
        }
        catch (RuleException error) { TempData["Alert"] = error.Message; }
        return RedirectToPage(new { Search, Role, Status, P });
    }
}
