using Microsoft.AspNetCore.Identity;
using System.Text.RegularExpressions;
using Saual.Domain;
namespace Saual.Data;
public record Account(string Id,string Login,string DisplayName,string PasswordHash,string Role="User",bool Blocked=false);
public record AccountSummary(string Id,string Login,string DisplayName,string Role,bool Blocked,int Surveys,int Responses);
public sealed class AccountStore(string path)
{
    readonly PasswordHasher<Account> hasher=new();
    public const string OwnerLogin="admin67";
    const string OwnerId="saual-platform-owner";
    static Account ReadAccount(System.Data.Common.DbDataReader r)=>new(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),r.GetString(4),Database.Int(r,5)!=0);
    public void Initialize(string? ownerPassword)
    {
        using var db=new Database(path,true);
        if(db.Postgres)
        {
            db.Run("ALTER TABLE Accounts ADD COLUMN IF NOT EXISTS RoleName TEXT NOT NULL DEFAULT 'User'");
            db.Run("ALTER TABLE Accounts ADD COLUMN IF NOT EXISTS Blocked INTEGER NOT NULL DEFAULT 0");
        }
        else
        {
            var columns=db.Read("PRAGMA table_info(Accounts)",r=>r.GetString(1));
            if(!columns.Contains("RoleName",StringComparer.OrdinalIgnoreCase)) db.Run("ALTER TABLE Accounts ADD COLUMN RoleName TEXT NOT NULL DEFAULT 'User'");
            if(!columns.Contains("Blocked",StringComparer.OrdinalIgnoreCase)) db.Run("ALTER TABLE Accounts ADD COLUMN Blocked INTEGER NOT NULL DEFAULT 0");
        }
        if(!string.IsNullOrWhiteSpace(ownerPassword) && ownerPassword.Length is >=8 and <=128)
        {
            var root=db.Read("SELECT Id,Login,DisplayName,PasswordHash,RoleName,Blocked FROM Accounts WHERE Id=@p0",ReadAccount,OwnerId).SingleOrDefault();
            if(root==null)
            {
                if(!db.Read("SELECT 1 FROM Accounts WHERE Login=@p0",r=>true,OwnerLogin).Any())
                {
                    root=new Account(OwnerId,OwnerLogin,"Бас әкімші","","SuperAdmin");
                    db.Run("INSERT INTO Accounts(Id,Login,DisplayName,PasswordHash,RoleName,Blocked) VALUES(@p0,@p1,@p2,@p3,'SuperAdmin',0)",root.Id,root.Login,root.DisplayName,hasher.HashPassword(root,ownerPassword));
                }
            }
            else
            {
                if(root.Login!=OwnerLogin)
                {
                    if(db.Read("SELECT 1 FROM Accounts WHERE Login=@p0 AND Id<>@p1",r=>true,OwnerLogin,OwnerId).Any())
                        throw new InvalidOperationException("Requested owner login is already in use.");
                    db.Run("UPDATE Accounts SET Login=@p0 WHERE Id=@p1",OwnerLogin,OwnerId);
                }
                if(hasher.VerifyHashedPassword(root,root.PasswordHash,ownerPassword)==PasswordVerificationResult.Failed)
                    db.Run("UPDATE Accounts SET PasswordHash=@p0 WHERE Id=@p1",hasher.HashPassword(root,ownerPassword),OwnerId);
            }
        }
        db.Commit();
    }
    public Account? Find(string id)
    {
        using var db=new Database(path);
        return db.Read("SELECT Id,Login,DisplayName,PasswordHash,RoleName,Blocked FROM Accounts WHERE Id=@p0",ReadAccount,id).SingleOrDefault();
    }
    public List<AccountSummary> List()
    {
        using var db=new Database(path);
        return db.Read("""
            SELECT a.Id,a.Login,a.DisplayName,a.RoleName,a.Blocked,
            (SELECT COUNT(*) FROM Surveys WHERE Owner=a.Id),
            (SELECT COUNT(*) FROM Submissions WHERE Respondent=a.Id)
            FROM Accounts a ORDER BY a.RoleName DESC,a.Login
            """,r=>new AccountSummary(r.GetString(0),r.GetString(1),r.GetString(2),r.GetString(3),Database.Int(r,4)!=0,Database.Int(r,5),Database.Int(r,6)));
    }
    public void Manage(string actorId,string id,string command)
    {
        using var db=new Database(path,true);
        var actor=db.Read("SELECT Id,Login,DisplayName,PasswordHash,RoleName,Blocked FROM Accounts WHERE Id=@p0",ReadAccount,actorId).SingleOrDefault();
        var target=db.Read("SELECT Id,Login,DisplayName,PasswordHash,RoleName,Blocked FROM Accounts WHERE Id=@p0",ReadAccount,id).SingleOrDefault();
        if(actor==null || actor.Blocked || actor.Role is not ("Admin" or "SuperAdmin") || target==null || target.Id==actorId || target.Role=="SuperAdmin" || (actor.Role!="SuperAdmin" && target.Role!="User"))
            throw new RuleException("Бұл әрекетке рұқсат жоқ.");
        switch(command)
        {
            case "block": db.Run("UPDATE Accounts SET Blocked=1 WHERE Id=@p0",id);break;
            case "unblock": db.Run("UPDATE Accounts SET Blocked=0 WHERE Id=@p0",id);break;
            case "grant" when actor.Role=="SuperAdmin": db.Run("UPDATE Accounts SET RoleName='Admin' WHERE Id=@p0",id);break;
            case "revoke" when actor.Role=="SuperAdmin": db.Run("UPDATE Accounts SET RoleName='User' WHERE Id=@p0",id);break;
            case "delete":
                db.Run("DELETE FROM Surveys WHERE Owner=@p0",id);
                db.Run("DELETE FROM Accounts WHERE Id=@p0",id);break;
            default:throw new RuleException("Әрекет табылмады.");
        }
        db.Commit();
    }
    public Account Register(string? login,string? name,string? password)
    {
        login=(login??"").Trim().ToLowerInvariant();name=(name??"").Trim();
        if(login==OwnerLogin)throw new RuleException("Бұл логин бос емес.");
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
        var a=db.Read("SELECT Id,Login,DisplayName,PasswordHash,RoleName,Blocked FROM Accounts WHERE Login=@p0",ReadAccount,login.Trim().ToLowerInvariant()).SingleOrDefault();
        return a!=null && !a.Blocked && hasher.VerifyHashedPassword(a,a.PasswordHash,password)!=PasswordVerificationResult.Failed?a:null;
    }
}
