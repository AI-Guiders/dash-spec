using DashSpec.Composition.Plugins.Builtins;
using DashSpec.Modeling.Parse.Layout;
using Microsoft.FSharp.Core;

namespace DashSpec.Composition.Shell;

/// <summary>
/// Embedded default shell board (presentation/layout/assembled-slot-plane, grid drawn with empty cells): the <c>host.ds</c> grid drawing is the single
/// no-silent-code default for documents that draw no grid of their own. Kernel-owned so every
/// composition root (web Host, dsc CLI) registers the same default — vocabulary parity
/// (plugins/composition/dsc-cli-composition-root, decision 3) includes the layout default.
/// </summary>
public static class DashSpecDefaultShell
{
    private const string EmbeddedResourceName = "stdlib/layouts/default_shell.ds";

    private static LayoutBoardDefinition? _board;

    /// <summary>The embedded default shell board: a regular ds layout module — a <c>grid</c>
    /// drawing plus the shell board — not code.</summary>
    public static LayoutBoardDefinition Board()
    {
        if (_board is { } board)
        {
            return board;
        }

        var text = DashSpecLanguageBuiltinPlugin.Instance.ReadEmbeddedUnit(EmbeddedResourceName);
        return _board = DashSpecLanguageBuiltinPlugin.Instance.ParseLayout(text);
    }

    /// <summary>The host default grid (presentation/layout/assembled-slot-plane, grid drawn with empty cells) — from the embedded board, never code.</summary>
    public static LayoutDefinition DefaultGrid()
    {
        var board = Board();
        if (board.GridColumns <= 0)
        {
            throw new InvalidOperationException(
                "Embedded default host.ds must carry a grid drawing: a 'grid [] [] …' block is required.");
        }

        return new LayoutDefinition { Columns = board.GridColumns };
    }

    /// <summary>Registers the grid default for the current process (both roots call this).</summary>
    public static void RegisterGridDefault() =>
        GridDefaultBridge.Default = FSharpOption<LayoutDefinition>.Some(DefaultGrid());
}
