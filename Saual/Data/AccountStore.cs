using Microsoft.AspNetCore.Identity;
using System.Text.RegularExpressions;
using Saual.Domain;
namespace Saual.Data;
public record Account(string Id,string Login,string DisplayName,string PasswordHash);
public sealed class AccountStore(string path)
{
    readonly PasswordHasher<Account> hasher=new();
    public Account Register(string? login,string? name,string? password)
    {
        login=(login??"").Trim().ToLowerInvariant();name=(name??"").Trim();
        if(!Regex.IsMatch(login,@"^[a-z0-9_.-]{3,40}$"))throw new RuleException("Логин 3–40 латын әрпі, сан немесе . _ - таңбаларынан тұруы керек.");
        if(name.Length is <2 or >60)throw new RuleException("Есім 2–60 таңбадан тұруы керек.");
        if(password==null||password.Length is <8 or >128)throw new RuleException("Құпиясөз 8–128 таңбадан тұруы керек.");
        using var db=new Database(path,true);
        if(db.Read("SELECT 1 FROM Accounts WHERE Login=@p0",r=>true,login).Any())throw new RuleException("Бұл логин бос емес.");
        var a=new Account(Guid.NewGuid().ToString("N"),login,name,"");
        a=a with{PasswordHash=hasher.HashPassword(a,password)};
        db.Run("INSERT INTO Accounts(Id,Login,DisplayName,PasswordHash) VALUES(@p0,@p1,@p2,@p3)",a.Id,a.Login,a.DisplayName,a.PasswordHash);
        db.Commit();return a;
    }
    public Account? Authenticate(string? login,string? password)
    {
        if(string.IsNullOrWhiteSpace(login)||string.IsNullOrEmpty(password)||login.Length>40||password.Length>128)return null;
        using var db=new Database(path);
        var a=db.Read("SELECT Id,Login,DisplayName,PasswordHash FROM Accounts WHERE Login=@p0",r=>new Account(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3)),login.Trim().ToLowerInvariant()).SingleOrDefault();
        return a!=null && hasher.VerifyHashedPassword(a,a.PasswordHash,password)!=PasswordVerificationResult.Failed?a:null;
    }
}
