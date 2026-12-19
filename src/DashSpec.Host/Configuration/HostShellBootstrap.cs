
using DashSpec.Abstractions.Viewer;
using DashSpec.Composition.Shell;
using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using DashSpec.Modeling.Parse.Layout;

namespace DashSpec.Host.Configuration;

/// <summary>
/// Planet-content Host shell from the host module (host/host-shell/dashhost-module / presentation/layout/assembled-slot-plane, shell from host module). The shell grid
/// comes from this module's scope-host board; the embedded <c>host.ds</c> default board serves
/// when the module carries none — one resolver (<see cref="ShellBoardSlotResolver"/>) places both.
/// </summary>
public sealed class HostShellBootstrap
{

    public required HostDocument Document { get; init; }

    public required string FullPath { get; init; }

    public string ProductTitle => GetPresentation("product_title") ?? "DashSpec";

    public string CatalogLabel => GetPresentation("catalog_label") ?? "Отчёт";

    /// <summary>
    /// Shell grid slots (presentation/layout/assembled-slot-plane, shell from host module): the scope-host board from this module, or the embedded
    /// <c>host.ds</c> default — the host renders the shell grid from these slots, content first.
    /// </summary>
    public IReadOnlyList<ViewerShellSlot> ShellSlots =>
        ShellBoardSlotResolver.Resolve(Document.ShellLayout?.Value ?? EmbeddedDefaultBoard());

    public bool ShowsSurface(string surface) =>
        Document.Surfaces.Count == 0
        || Document.Surfaces.Contains(surface, StringComparer.OrdinalIgnoreCase);

    /// <summary>Menu policy (the host module's `menu` block, language/report/author-navigation-surface).</summary>
    public ViewerMenuPolicy Menu => new(
        Sections: (GetPresentation("menu_sections") ?? string.Empty).Trim().ToLowerInvariant() switch
        {
            "siblings" => ViewerMenuSectionsMode.Siblings,
            "none" => ViewerMenuSectionsMode.None,
            _ => ViewerMenuSectionsMode.All,
        },
        CollapseDuplicateSection: (GetPresentation("menu_collapse_duplicate") ?? string.Empty).Trim().ToLowerInvariant()
            is "true" or "yes" or "1");


    /// <summary>
    /// The embedded default shell board (<c>host.ds</c>): kernel-owned
    /// (<see cref="DashSpec.Composition.Shell.DashSpecDefaultShell"/>) so the web Host and dsc
    /// register the same default board.
    /// </summary>
    private LayoutBoardDefinition EmbeddedDefaultBoard() => DashSpecDefaultShell.Board();

    private string? GetPresentation(string key)
    {
        // Host block (presentation/render-stack/stack-choice-and-theme-token): the `host` block is the settings home — it wins over the legacy blocks.
        if (Document.Host.TryGetValue(key, out var fromHost) && !string.IsNullOrWhiteSpace(fromHost))
        {
            return fromHost.Trim();
        }

        return Document.Presentation.TryGetValue(key, out var value) && !string.IsNullOrWhiteSpace(value)
            ? value.Trim()
            : null;
    }
}
