using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>language/diagram/data-families-by-plugins: the card pipeline builds any declared family through its builder, with no branch on a family id.</summary>
public sealed class DataFamilyPipelineTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "DashSpec.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("DashSpec.slnx not found above the test output.");
    }

    [Theory]
    [InlineData("src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderService.cs")]
    [InlineData("src/DashSpec.Surface.Blazor/Services/Rendering/CardRenderSkeletonFactory.cs")]
    public void Card_pipeline_does_not_branch_on_a_family_id(string file)
    {
        var source = File.ReadAllText(Path.Combine(RepoRoot(), file));

        Assert.DoesNotContain("DataFamilyIds.", source, StringComparison.Ordinal);
    }
}
