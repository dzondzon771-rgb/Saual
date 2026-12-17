using System.ComponentModel.DataAnnotations;
using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.Identity;
using Saual.Domain;

namespace Saual.Data;

public record Account(string Id, string Name, string Email, string Role, int Revision = 0)
{
    public const string RevisionClaim = "account_revision";

    public Task SignIn(HttpContext context)
    {
        const string scheme = CookieAuthenticationDefaults.AuthenticationScheme;
        var identity = new ClaimsIdentity([
            new Claim(ClaimTypes.NameIdentifier, Id),
            new Claim(ClaimTypes.Name, Name),
            new Claim(ClaimTypes.Email, Email),
            new Claim(ClaimTypes.Role, Role),
            new Claim(RevisionClaim, Revision.ToString(System.Globalization.CultureInfo.InvariantCulture))
        ], scheme);
        return context.SignInAsync(scheme, new ClaimsPrincipal(identity));
    }
}

public sealed class AccountStore(string path)
{
    readonly PasswordHasher<Account> hasher = new();

    public Account Register(string name, string email, string password, string role)
    {
        name = name.Trim();
        email = email.Trim();
        if (name.Length is < 2 or > 64 || name.Any(char.IsControl))
            throw new RuleException("Аты-жөніңізді енгізіңіз (2–64 таңба).");
        if (email.Length > 254 || !new EmailAddressAttribute().IsValid(email) || email.Any(char.IsWhiteSpace))
            throw new RuleException("Электрондық пошта мекенжайын тексеріңіз.");
        if (password.Length is < 8 or > 128 || string.IsNullOrWhiteSpace(password))
            throw new RuleException("Құпиясөз 8–128 таңбадан тұруы керек.");
        if (role is not ("student" or "teacher"))
            throw new RuleException("Студент немесе оқытушы рөлін таңдаңыз.");

        var user = new Account(Guid.NewGuid().ToString("N"), name, email, role);
        var hash = hasher.HashPassword(user, password);
        using var db = new Database(path, true);
        db.Run("""
            INSERT INTO Accounts(Id, Name, Email, EmailKey, PasswordHash, Role, Registered)
            VALUES (@p0,@p1,@p2,@p3,@p4,@p5,@p6) ON CONFLICT(EmailKey) DO NOTHING
            """, user.Id, name, email, email.ToUpperInvariant(), hash, role, Labels.Now);
        if (db.Read("SELECT changes()", r => r.GetInt32(0)).Single() == 0)
            throw new RuleException("Бұл пошта тіркелген. Жүйеге кіріңіз.");
        db.Commit();
        return user;
    }

    public Account? Authenticate(string email, string password)
    {
        if (email.Length > 254 || password.Length is 0 or > 128) return null;
        using var db = new Database(path);
        var row = db.Read("""
            SELECT Id,Name,Email,Role,PasswordHash,Revision FROM Accounts WHERE EmailKey=@p0 AND Blocked=0
            """, r => new {
                Account = new Account(r.GetString(0), r.GetString(1), r.GetString(2), r.GetString(3), r.GetInt32(5)),
                Hash = r.GetString(4)
            }, email.Trim().ToUpperInvariant()).SingleOrDefault();
        if (row == null || hasher.VerifyHashedPassword(row.Account, row.Hash, password) == PasswordVerificationResult.Failed)
            return null;
        return row.Account;
    }

    public bool IsCurrent(string id, string role, int revision)
    {
        using var db = new Database(path);
        return db.Read("""
            SELECT 1 FROM Accounts WHERE Id=@p0 AND Role=@p1 AND Revision=@p2 AND Blocked=0
            """, _ => true, id, role, revision).Any();
    }
}
