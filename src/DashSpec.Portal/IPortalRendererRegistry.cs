using System.Collections.Concurrent;
using DashSpec.Modeling.Parse.Syntax;
using DashSpec.Modeling.Parse.Texts;
using Microsoft.AspNetCore.Components;

namespace DashSpec.Portal;

/// <summary>
/// Typed parameter contract for stack-bound documentation portal renderers (DASHSPEC-ADR-0140).
/// </summary>
public sealed class PortalRenderContext
{
    public required DashSpecCompiledBook Book { get; init; }

    public required SurfaceTextCatalog Texts { get; init; }

    public required DashSpecCompiledBookPage? ActivePage { get; init; }

    public required DashSpecSymbolDoc? ActiveSymbol { get; init; }

    public required string Search { get; init; }

    public required bool TreeCollapsed { get; init; }

    public required bool TocCollapsed { get; init; }

    public required ISet<string> ExpandedPages { get; init; }

    public required EventCallback<string> OnSearchChanged { get; init; }

    public required EventCallback OnToggleTree { get; init; }

    public required EventCallback OnToggleToc { get; init; }

    public required EventCallback<DashSpecCompiledBookPage> OnSelectChapter { get; init; }

    public required EventCallback<DashSpecCompiledBookPage> OnToggleChapter { get; init; }

    public required EventCallback<(DashSpecCompiledBookPage? Page, DashSpecSymbolDoc Symbol)> OnSelectSymbol { get; init; }

    public required EventCallback<string> OnNavigateToSymbolId { get; init; }

    public required Func<string, RenderFragment> RenderRichText { get; init; }

    public required Func<string, string, RenderFragment> RenderEmbeddedReport { get; init; }
}

public sealed record PortalRendererRegistration(string StackName, Type ComponentType);

/// <summary>
/// Routes the active <c>IRenderStackSettings.HostStack</c> (<c>radzen</c> | <c>selfmade</c>)
/// to the corresponding documentation portal renderer component (DASHSPEC-ADR-0140).
/// </summary>
public interface IPortalRendererRegistry
{
    void RegisterRenderer(string stackName, Type componentType);

    Type? ResolveRenderer(string? stackName);
}

public sealed class PortalRendererRegistry : IPortalRendererRegistry
{
    private readonly ConcurrentDictionary<string, Type> _byStack = new(StringComparer.OrdinalIgnoreCase);

    public PortalRendererRegistry(IEnumerable<PortalRendererRegistration>? registrations = null)
    {
        if (registrations is not null)
        {
            foreach (var reg in registrations)
            {
                RegisterRenderer(reg.StackName, reg.ComponentType);
            }
        }
    }

    public void RegisterRenderer(string stackName, Type componentType)
    {
        if (!string.IsNullOrWhiteSpace(stackName) && componentType is not null)
        {
            _byStack[stackName.Trim()] = componentType;
        }
    }

    public Type? ResolveRenderer(string? stackName)
    {
        var key = string.IsNullOrWhiteSpace(stackName) ? "selfmade" : stackName.Trim();
        if (_byStack.TryGetValue(key, out var found))
        {
            return found;
        }

        if (_byStack.TryGetValue("selfmade", out var fallback))
        {
            return fallback;
        }

        return _byStack.Values.FirstOrDefault();
    }
}
