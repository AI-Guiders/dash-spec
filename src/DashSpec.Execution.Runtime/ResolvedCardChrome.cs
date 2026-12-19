namespace DashSpec.Execution.Runtime;

/// <summary>Card title for chrome vs accessibility/export (compiler/resolution/registry, <c>card.chrome_title</c>).</summary>
public sealed record ResolvedCardChrome(
    string Title,
    bool ShowChromeTitle)
{
    public static ResolvedCardChrome Visible(string title) => new(title, true);

    public static ResolvedCardChrome Suppressed(string title) => new(title, false);
}
