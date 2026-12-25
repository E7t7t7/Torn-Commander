using System.Windows.Forms;
using Microsoft.Web.WebView2.Core;
using Microsoft.Web.WebView2.WinForms;

namespace TornCommander;

/// <summary>Disables every in-Commander route for inserting clipboard text into a Torn page.</summary>
internal static class WebViewPasteGuard
{
    public static async Task InstallAsync(WebView2 view, Action<string>? blocked = null, string? initialUrl = null)
    {
        var core = view.CoreWebView2 ?? throw new InvalidOperationException("WebView2 is not initialized.");
        var scriptPath = Path.Combine(AppContext.BaseDirectory, "BundledScripts", "Torn_Paste_Guard.js");
        var script = await File.ReadAllTextAsync(scriptPath);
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
