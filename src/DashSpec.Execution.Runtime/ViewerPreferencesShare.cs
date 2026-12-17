namespace DashSpec.Execution.Runtime;

/// <summary>
/// Lets a nested scope (a preview of a report inside the Control Center) read the same saved layer as the
/// scope that edits it, instead of seeding its own copy from the request cookies.
/// </summary>
public sealed class ViewerPreferencesShare
{
    public ViewerPreferences? Shared { get; set; }
}
