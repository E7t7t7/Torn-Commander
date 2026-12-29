using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace TornCommander;

/// <summary>Disables every in-Commander route for inserting clipboard text into a Torn page.</summary>
internal static class WebViewPasteGuard
{
    private sealed class PuzzlePermission { public string Key { get; } = Guid.NewGuid().ToString("N"); }
    private static readonly System.Runtime.CompilerServices.ConditionalWeakTable<WebView2, PuzzlePermission> PuzzleKeys = new();

    public static async Task SetPuzzleEntryAsync(WebView2 view, bool enabled)
    {
        if (view.IsDisposed || view.CoreWebView2 is not { } core) return;
        if (!enabled) {
            await core.ExecuteScriptAsync("window.__tcGamePasteGuard?.setPuzzleEntry(null,false)").WaitAsync(TimeSpan.FromSeconds(4));
            return;
        }
        if (!PuzzleKeys.TryGetValue(view, out var permission)) throw new InvalidDataException("Reopen the cracking tab to enable letter buttons.");
        var result = await core.ExecuteScriptAsync(
            "['https://www.torn.com','https://torn.com'].includes(location.origin) && location.pathname === '/page.php' && " +
            "new URLSearchParams(location.search).get('sid') === 'crimes' && location.hash === '#/cracking' && " +
            $"window.__tcGamePasteGuard?.setPuzzleEntry('{permission.Key}',true)").WaitAsync(TimeSpan.FromSeconds(4));
        if (result != "true") throw new InvalidDataException("Open this account’s cracking board before using letter buttons.");
    }

    public static async Task InstallAsync(WebView2 view, Action<string>? blocked = null, string? initialUrl = null)
    {
        var core = view.CoreWebView2 ?? throw new InvalidOperationException("WebView2 is not initialized.");
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "BundledScripts", "Torn_Paste_Guard.js");
        var script = (await File.ReadAllTextAsync(scriptPath)).Replace("__NATIVE_PUZZLE_KEY__",
            PuzzleKeys.GetValue(view, _ => new PuzzlePermission()).Key);
        core.Settings.AreDefaultContextMenusEnabled = !IsTornUrl(view.Source?.ToString() ?? initialUrl);
        view.KeyDown += (_, e) =>
        {
            if (!IsTornUrl(core.Source)) return;
            var isPaste = e.KeyCode == Keys.V && e.Control;
            var isShiftInsert = e.KeyCode == Keys.Insert && e.Shift;
            if (isPaste || isShiftInsert) { e.Handled = true; e.SuppressKeyPress = true; blocked?.Invoke("Paste blocked. Commander will not insert clipboard text into Torn."); }
        };
        await core.AddScriptToExecuteOnDocumentCreatedAsync(script);
        await core.ExecuteScriptAsync(script);
    }

    private static bool IsTornUrl(string? raw)
        => Uri.TryCreate(raw, UriKind.Absolute, out var uri) && uri.Scheme == "https" && TornRoutes.IsTornHost(uri.Host);
}
