namespace DashSpec.Abstractions.Viewer;

/// <summary>
/// The viewer-layer target of surface-wide settings (the stack's theme, …): stands beside diagram kinds and slot
/// roles (presentation/viewer/local-overrides). A declaration with this target is offered once, not per diagram kind.
/// </summary>
public static class ViewerAppTargets
{
    public const string Target = "app";

    public const string Family = "app";
}
