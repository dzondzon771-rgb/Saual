using Saual.Domain;

namespace Saual.Data;

public record Member(string Id, string Name, string Email, string Role, DateTime? Registered,
    bool Blocked, int Revision, int Surveys);

public record DirectoryPage(List<Member> Members, int Total, int Students, int Teachers, int Blocked,
    int Matches, int Number, int Pages);

public sealed class MemberDirectory(string path)
{
    public const int PageSize = 12;

    public DirectoryPage List(string search, string role, string status, int page)
    {
        using var db = new Database(path);
        var totals = db.Read("""
            SELECT COUNT(*), COUNT(*) FILTER (WHERE Role='student'),
                   COUNT(*) FILTER (WHERE Role='teacher'), COUNT(*) FILTER (WHERE Blocked=1)
            FROM Accounts
            """, r => (All:r.GetInt32(0), Students:r.GetInt32(1), Teachers:r.GetInt32(2), Blocked:r.GetInt32(3))).Single();

        // SQLite's built-in upper() only folds ASCII. Match Kazakh names as well.
        db.EnableTextSearch();
        const string filter = """
            FROM Accounts a
            WHERE (@p0='' OR contains_ci(a.Name,@p0) OR contains_ci(a.Email,@p0))
              AND (@p1='' OR a.Role=@p1)
              AND (@p2='' OR (@p2='blocked' AND a.Blocked=1) OR (@p2='active' AND a.Blocked=0))
            """;
        int count = db.Read("SELECT COUNT(*) " + filter, r => r.GetInt32(0), search, role, status).Single();
        int pages = Math.Max(1, (count + PageSize - 1) / PageSize);
        int number = Math.Clamp(page, 1, pages);
        var members = db.Read("""
            SELECT a.Id,a.Name,a.Email,a.Role,a.Registered,a.Blocked,a.Revision,
                   (SELECT COUNT(*) FROM Surveys s WHERE s.OwnerId=a.Id)
            """ + " " + filter + " ORDER BY a.rowid DESC LIMIT @p3 OFFSET @p4",
            r => new Member(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3),
                r.IsDBNull(4) ? null : r.GetDateTime(4), r.GetBoolean(5), r.GetInt32(6), r.GetInt32(7)),
            search, role, status, PageSize, (number-1)*PageSize);
        return new(members, totals.All, totals.Students, totals.Teachers, totals.Blocked, count, number, pages);
    }

    public bool Update(string id, int revision, string role, string status)
    {
        if (role is not ("student" or "teacher") || status is not ("active" or "blocked"))
            throw new RuleException("Рөл мен аккаунт күйін тексеріңіз.");
        bool blocked = status == "blocked";
        using var db = new Database(path, true);
        var current = db.Read("SELECT Role, Blocked FROM Accounts WHERE Id=@p0 AND Revision=@p1",
            r => new { Role = r.GetString(0), Blocked = r.GetBoolean(1) }, id, revision).SingleOrDefault();
        if (current == null)
            throw new RuleException("Аккаунт өзгерді немесе табылмады. Тізімді жаңартып, қайта көріңіз.");
        if (current.Role == role && current.Blocked == blocked) return false;
        db.Run("UPDATE Accounts SET Role=@p0, Blocked=@p1, Revision=Revision+1 WHERE Id=@p2", role, blocked, id);
        db.Commit();
        return true;
    }
}
