using System.Globalization;
using DashSpec.Modeling.Parse.Texts;
using DashSpec.Surface.Blazor.Resources;
using Microsoft.Extensions.Localization;

namespace DashSpec.Surface.Blazor.Services.Localization;

/// <summary>
/// UI copy SSOT (ADR-0077 / ADR-0140): resolves keys from declarative <c>stdlib/texts/surface.{ru,en}.ds</c>
/// (<see cref="SurfaceTextCatalog"/>) first, falling back to <see cref="HostStrings"/> resx.
/// Culture comes from <see cref="CultureInfo.CurrentUICulture"/>,
/// set by RequestLocalization middleware and <c>CultureInfo.DefaultThreadCurrentUICulture</c> (Blazor Server circuits).
/// </summary>
public sealed class DashboardLocalizer(IStringLocalizer<HostStrings> localizer)
{
    /// <summary>Localized string for a key (surface.ds catalog first, then resx, then key fallback).</summary>
    public string T(string key)
    {
        var surfaceTexts = SurfaceTextCatalog.ForLanguage(CultureInfo.CurrentUICulture.Name);
        var label = surfaceTexts.Get(key);
        if (!string.IsNullOrEmpty(label) && !string.Equals(label, key, StringComparison.Ordinal))
        {
            return label;
        }

        return localizer[key];
    }

    /// <summary>Localized message with format placeholders (<c>{0}</c>, <c>{1}</c>, …).</summary>
    public string T(string key, params object?[] args)
    {
        if (args.Length == 0)
        {
            return T(key);
        }

        var surfaceTexts = SurfaceTextCatalog.ForLanguage(CultureInfo.CurrentUICulture.Name);
        var template = surfaceTexts.Get(key);
        if (!string.IsNullOrEmpty(template) && !string.Equals(template, key, StringComparison.Ordinal))
        {
            return string.Format(CultureInfo.CurrentUICulture, template, args);
        }

        return localizer[key, Array.ConvertAll(args, static value => value!)];
    }
}
