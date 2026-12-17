using System.Diagnostics;
using System.Security.Claims;
using System.Threading.RateLimiting;
using System.Globalization;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http.Features;
using Saual.Data;

var culture = CultureInfo.GetCultureInfo("kk-KZ");
CultureInfo.DefaultThreadCurrentCulture = culture;
CultureInfo.DefaultThreadCurrentUICulture = culture;

var published = Directory.Exists(Path.Combine(AppContext.BaseDirectory,"wwwroot"));
var builder = WebApplication.CreateBuilder(new WebApplicationOptions {
    Args=args, ContentRootPath=published ? AppContext.BaseDirectory : Directory.GetCurrentDirectory()
});
var data = builder.Configuration["SAUAL_DATA"] ?? Path.Combine(
    Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Saual");
Directory.CreateDirectory(data);
builder.Services.AddDataProtection().PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(data,"keys")))
    .SetApplicationName("Saual");
var dbPath = Path.Combine(data,"saual.db");
new SurveyStore(dbPath).Initialize(builder.Configuration["SAUAL_SAMPLES"]!="0");
builder.Services.AddSingleton(new AccountStore(dbPath));
builder.Services.AddHttpContextAccessor();
builder.Services.AddScoped(sp =>
{
    var user = sp.GetRequiredService<IHttpContextAccessor>().HttpContext!.User;
    // Only an administrator can access legacy surveys with a NULL owner.
    string? owner = user.IsInRole("admin") ? null : user.FindFirstValue(ClaimTypes.NameIdentifier) ?? "";
    return new SurveyStore(dbPath, owner);
});
builder.Services.Configure<FormOptions>(o => { o.ValueCountLimit=1600; });
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.LoginPath="/auth/login";
    o.Cookie.Name="Saual.Account";
    o.ExpireTimeSpan=TimeSpan.FromHours(8);
});
builder.Services.AddRateLimiter(options =>
{
    options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    options.GlobalLimiter = PartitionedRateLimiter.Create<HttpContext,string>(ctx =>
    {
        if (!HttpMethods.IsPost(ctx.Request.Method) ||
            !(ctx.Request.Path.StartsWithSegments("/auth") || ctx.Request.Path.StartsWithSegments("/login")))
            return RateLimitPartition.GetNoLimiter("other");
        return RateLimitPartition.GetFixedWindowLimiter(ctx.Connection.RemoteIpAddress?.ToString() ?? "unknown",
            _ => new FixedWindowRateLimiterOptions { PermitLimit = 20, Window = TimeSpan.FromMinutes(1) });
    });
});
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AllowAnonymousToPage("/Account");
    options.Conventions.AllowAnonymousToPage("/Catalog");
    options.Conventions.AllowAnonymousToPage("/Home");
    options.Conventions.AllowAnonymousToPage("/Answer");
    options.Conventions.AllowAnonymousToPage("/Login");
    options.Conventions.AllowAnonymousToPage("/Error");
});
bool launch = OperatingSystem.IsWindows() && (published || builder.Configuration["SAUAL_OPEN"]=="1")
              && string.IsNullOrWhiteSpace(builder.Configuration["urls"]);
if (launch) builder.WebHost.UseUrls("http://127.0.0.1:0");
else if (string.IsNullOrWhiteSpace(builder.Configuration["urls"])) builder.WebHost.UseUrls("http://127.0.0.1:5148");

var app = builder.Build();
app.UseExceptionHandler("/Error");
app.UseStatusCodePagesWithReExecute("/Error","?code={0}");
app.Use(async (ctx,next)=>{
    ctx.Response.Headers["X-Content-Type-Options"]="nosniff";
    ctx.Response.Headers["Referrer-Policy"]="same-origin";
    ctx.Response.Headers["Content-Security-Policy"]="default-src 'self'; style-src 'self' 'unsafe-inline'; img-src 'self' data:; object-src 'none'; base-uri 'self'; form-action 'self'";
    ctx.Response.Headers.CacheControl="no-store";
    await next();
});
app.UseStaticFiles();
app.UseRouting();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapRazorPages();
if (launch)
{
    app.Lifetime.ApplicationStarted.Register(() =>
    {
        var url=app.Urls.First();
        Console.WriteLine($"Saual | {url} | Шығу үшін Ctrl+C басыңыз.");
        try { Process.Start(new ProcessStartInfo(url){ UseShellExecute=true }); }
        catch { Console.WriteLine("Мекенжайды браузерде ашыңыз."); }
    });
}
app.Run();
