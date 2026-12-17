namespace DashSpec.Abstractions.Viz;

/// <summary>Picks the host stack named by <c>render =</c>. An unknown name is an error, never a silent first stack.</summary>
public static class RenderStackChoice
{
    public static IRenderStack Pick(IReadOnlyCollection<IRenderStack> stacks, string name) =>
        stacks.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase))
        ?? throw new InvalidOperationException(
            $"Render stack '{name}' is not registered. Registered stacks: {string.Join(", ", stacks.Select(s => s.Name).Order())}.");
}