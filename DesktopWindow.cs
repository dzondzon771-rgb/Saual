#if SAUAL_DESKTOP
using System.Drawing;
using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;
using WinApp = System.Windows.Forms.Application;

namespace Saual;

// Windows desktop host. The original Razor UI and C# business logic are reused.
internal sealed class DesktopWindow : Form
{
    private readonly Uri home;
    private readonly WebView2 view = new() { Dock = DockStyle.Fill };
    private readonly ToolStripButton back = new("‹ Назад") { Enabled = false };
    private readonly ToolStripButton forward = new("Вперёд ›") { Enabled = false };
    private readonly ToolStripLabel status = new("Загрузка…");
    private bool ready;

    private DesktopWindow(string url)
    {
        home = new Uri(url);
        Text = "Saual — Электрондық сауалнама жүйесі";
        StartPosition = FormStartPosition.CenterScreen;
        Size = new Size(1280, 820);
        MinimumSize = new Size(780, 540);
        BackColor = Color.White;
        Icon = System.Drawing.Icon.ExtractAssociatedIcon(Environment.ProcessPath!);
        var bar = new ToolStrip { Dock = DockStyle.Top, GripStyle = ToolStripGripStyle.Hidden,
            Padding = new Padding(8, 5, 8, 5), BackColor = Color.FromArgb(241, 245, 249),
            Font = new Font("Segoe UI", 10), RenderMode = ToolStripRenderMode.System };
        var start = new ToolStripButton("Главная");
        var refresh = new ToolStripButton("Обновить");
        var print = new ToolStripButton("Печать / PDF");
        bar.Items.AddRange(new ToolStripItem[] { back, forward, start, refresh,
            new ToolStripSeparator(), print, new ToolStripSeparator(), status });
        back.Click += (_, _) => { if (ready && view.CanGoBack) view.GoBack(); };
        forward.Click += (_, _) => { if (ready && view.CanGoForward) view.GoForward(); };
        start.Click += (_, _) => { if (ready) view.CoreWebView2.Navigate(home.AbsoluteUri); };
        refresh.Click += (_, _) => { if (ready) view.Reload(); };
        print.Click += (_, _) => { if (ready) view.CoreWebView2.ShowPrintUI(CoreWebView2PrintDialogKind.Browser); };
        Controls.Add(view);
        Controls.Add(bar);
        Shown += async (_, _) => await InitializeView();
    }

    private bool IsLocal(string url) => Uri.TryCreate(url, UriKind.Absolute, out var u)
        && u.Scheme == home.Scheme && u.Host == home.Host && u.Port == home.Port;

    private async Task InitializeView()
    {
        try
        {
            var profile = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "Saual", "DesktopWebView");
            var env = await CoreWebView2Environment.CreateAsync(userDataFolder: profile);
            await view.EnsureCoreWebView2Async(env);
            if (IsDisposed) return;
            var core = view.CoreWebView2;
            core.Settings.AreDevToolsEnabled = false;
            core.Settings.IsStatusBarEnabled = false;
            core.NavigationStarting += (_, e) => { if (!IsLocal(e.Uri)) e.Cancel = true; };
            // Answer and preview links are opened inside the app, not in an external browser.
            core.NewWindowRequested += (_, e) => {
                e.Handled = true;
                if (IsLocal(e.Uri)) core.Navigate(e.Uri);
            };
            core.HistoryChanged += (_, _) => {
                back.Enabled = view.CanGoBack;
                forward.Enabled = view.CanGoForward;
            };
            core.NavigationCompleted += (_, e) => {
                status.Text = e.IsSuccess ? "Локальное приложение" : "Ошибка загрузки — нажмите Обновить";
            };
            ready = true;
            core.Navigate(home.AbsoluteUri);
        }
        catch (Exception ex)
        {
            if (IsDisposed) return;
            MessageBox.Show(this, "Не удалось открыть окно Saual. Проверьте, установлен ли Microsoft Edge WebView2 Runtime.\n\n" + ex.Message,
                "Saual", MessageBoxButtons.OK, MessageBoxIcon.Error);
            Close();
        }
    }

    public static void Run(Func<WebApplication> factory)
    {
        WinApp.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        WinApp.EnableVisualStyles();
        WinApp.SetCompatibleTextRenderingDefault(false);
        using var mutex = new Mutex(true, "Local\\SaualDesktop", out bool first);
        if (!first) { MessageBox.Show("Saual уже запущен.", "Saual"); return; }
        WebApplication? app = null;
        try
        {
            app = factory();
            app.StartAsync().GetAwaiter().GetResult();
            using var window = new DesktopWindow(app.Urls.Single());
            WinApp.Run(window);
        }
        catch (Exception ex)
        {
            MessageBox.Show("Не удалось запустить Saual:\n" + ex.Message, "Saual", MessageBoxButtons.OK, MessageBoxIcon.Error);
        }
        finally
        {
            if (app != null)
            {
                try { using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(5)); app.StopAsync(timeout.Token).GetAwaiter().GetResult(); }
                catch { }
                try { app.DisposeAsync().AsTask().GetAwaiter().GetResult(); } catch { }
            }
        }
    }
}
#endif
