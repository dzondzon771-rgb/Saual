using System.Diagnostics;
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
var database=builder.Configuration["DATABASE_URL"];
var location=string.IsNullOrWhiteSpace(database)?Path.Combine(data,"saual.db"):database;
var store=new SurveyStore(location);
store.Initialize(builder.Configuration["SAUAL_SAMPLES"]!="0");
builder.Services.AddSingleton(store);
var accounts=new AccountStore(location);
accounts.Initialize(builder.Configuration["SAUAL_ADMIN_PASSWORD"]);
builder.Services.AddSingleton(accounts);
builder.Services.AddAuthorization(o=>o.AddPolicy("PlatformAdmin",p=>p.RequireRole("SuperAdmin","Admin")));
builder.Services.Configure<FormOptions>(o => { o.ValueCountLimit=1600; });
builder.Services.AddAuthentication(CookieAuthenticationDefaults.AuthenticationScheme).AddCookie(o =>
{
    o.LoginPath="/login";
    o.Cookie.Name="Saual.Session";
    o.ExpireTimeSpan=TimeSpan.FromDays(14);
    o.Cookie.HttpOnly=true;
    o.Cookie.SameSite=SameSiteMode.Lax;
    if(!string.IsNullOrWhiteSpace(database)) o.Cookie.SecurePolicy=CookieSecurePolicy.Always;
    o.AccessDeniedPath="/denied";
    o.Events.OnValidatePrincipal=ctx=>{
        var id=ctx.Principal?.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
        var account=string.IsNullOrEmpty(id)?null:accounts.Find(id);
        if(account==null || account.Blocked || !ctx.Principal!.IsInRole(account.Role))
            ctx.RejectPrincipal();
        return Task.CompletedTask;
    };
});
bool secured = !string.IsNullOrWhiteSpace(builder.Configuration["SAUAL_ADMIN_PASSWORD"]);
builder.Services.AddRazorPages(options =>
{
    options.Conventions.AuthorizeFolder("/");
    options.Conventions.AuthorizePage("/SuperAdmin","PlatformAdmin");
    options.Conventions.AllowAnonymousToPage("/Denied");
    options.Conventions.AllowAnonymousToPage("/Home");
    options.Conventions.AllowAnonymousToPage("/Register");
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
