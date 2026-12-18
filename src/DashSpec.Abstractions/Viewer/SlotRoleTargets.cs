namespace DashSpec.Abstractions.Viewer;

/// <summary>The viewer-layer target of a slot role: roles stand beside diagram kinds as places a setting can belong to.</summary>
public static class SlotRoleTargets
{
    public const string Family = "slot";

    public static string For(string role) => $"{Family}_{role}";

    public static bool TryRole(string target, out string role)
    {
        role = target.StartsWith(Family + "_", StringComparison.Ordinal) ? target[(Family.Length + 1)..] : string.Empty;
        return role.Length > 0;
    }
}
