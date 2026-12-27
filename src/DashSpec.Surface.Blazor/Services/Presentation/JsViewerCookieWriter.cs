using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using Microsoft.JSInterop;

namespace DashSpec.Surface.Blazor.Services.Presentation;

/// <summary>Writes viewer-preference cookies in the browser from the circuit (dashspec-viewer-prefs.js).</summary>
#pragma warning disable BL0016 // viewer cookies are written only from interactive circuit events
public sealed class JsViewerCookieWriter(IJSRuntime js) : IViewerCookieWriter
{
    public async Task WriteAsync(string name, string? value)
    {
        await js.InvokeVoidAsync("dashspecViewerPrefs.set", name, value).ConfigureAwait(false);
        // Surface-wide viewer settings (the stack's theme) sit in the static head: re-render it after the write.
        if (string.Equals(name, ViewerPreferenceCookies.Name(ViewerAppTargets.Target), StringComparison.Ordinal))
        {
            await js.InvokeVoidAsync("dashspecViewerPrefs.reload").ConfigureAwait(false);
        }
    }
}
