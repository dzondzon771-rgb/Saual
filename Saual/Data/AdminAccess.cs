using System.Net;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Identity;
using Saual.Domain;

namespace Saual.Data;

public sealed class AdminAccess(string path, IConfiguration configuration)
{
    readonly PasswordHasher<Account> hasher = new();
    readonly string? password = configuration["SAUAL_ADMIN_PASSWORD"];
    readonly string? setupHash = configuration["SAUAL_ADMIN_SETUP_HASH"];

    // Previous passwordless sessions cannot be used to access the directory.
    public Account Admin { get; } = new("admin", "Әкімші", "", "admin", RandomNumberGenerator.GetInt32(1, int.MaxValue));
    public bool RequiresCode => !string.IsNullOrWhiteSpace(setupHash);
    bool Configured => !string.IsNullOrWhiteSpace(password);

    string? ReadHash()
    {
        using var db = new Database(path);
        return db.Read("SELECT PasswordHash FROM AdminAccess WHERE Id=1", r => r.GetString(0)).SingleOrDefault();
    }

    public bool IsSet => Configured || ReadHash() != null;

    public bool CanSetPassword(HttpContext context) => RequiresCode ||
        (context.Request.Host.Host is "localhost" or "127.0.0.1" or "[::1]"
        && context.Connection.RemoteIpAddress is { } remote && IPAddress.IsLoopback(remote)
        && context.Connection.LocalIpAddress is { } local && IPAddress.IsLoopback(local)
        && !context.Request.Headers.ContainsKey("X-Forwarded-For") && !context.Request.Headers.ContainsKey("Forwarded"));

    public void SetPassword(HttpContext context, string code, string value, string confirm)
    {
        if (Configured || !CanSetPassword(context))
            throw new RuleException("Құпиясөзді осы жерден орнату мүмкін емес.");
        if (RequiresCode)
        {
            var actual = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(code.Trim())));
            if (!CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(actual),
                    Encoding.ASCII.GetBytes(setupHash!.ToUpperInvariant())))
                throw new RuleException("Бір реттік код қате.");
        }
        if (value.Length is < 12 or > 128 || string.IsNullOrWhiteSpace(value))
            throw new RuleException("Құпиясөз 12–128 таңбадан тұруы керек.");
        if (value != confirm) throw new RuleException("Құпиясөздер сәйкес келмейді.");
        var hash = hasher.HashPassword(Admin, value);
        using var db = new Database(path, true);
        db.Run("INSERT INTO AdminAccess(Id, PasswordHash) VALUES(1,@p0) ON CONFLICT(Id) DO NOTHING", hash);
        if (db.Read("SELECT changes()", r => r.GetInt32(0)).Single() != 1)
            throw new RuleException("Құпиясөз орнатылған. Жүйеге кіріңіз.");
        db.Commit();
    }

    public bool Authenticate(string value)
    {
        if (Configured)
            return CryptographicOperations.FixedTimeEquals(Encoding.UTF8.GetBytes(password!), Encoding.UTF8.GetBytes(value));
        return ReadHash() is { } hash && hasher.VerifyHashedPassword(Admin, hash, value) != PasswordVerificationResult.Failed;
    }
}
