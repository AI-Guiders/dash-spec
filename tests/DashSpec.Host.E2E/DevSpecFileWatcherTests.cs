using DashSpec.Host.Services.Dev;
using Xunit;

namespace DashSpec.Host.E2E;

/// <summary>
/// design/host/dev-spec/resolve-and-dashboard-palette: the dev watcher follows the living file types of a
/// report folder — unit files, runtime settings and SQL — and none of the retired module types.
/// </summary>
public sealed class DevSpecFileWatcherTests
{
    [Theory]
    [InlineData(".ds")]
    [InlineData(".DS")]
    [InlineData(".toml")]
    [InlineData(".sql")]
    public void Watches_the_living_file_types(string extension)
    {
        Assert.True(DevSpecFileWatcherService.IsWatchedExtension(extension));
    }

    [Theory]
    [InlineData(".dashspec")]
    [InlineData(".dashdiagram")]
    [InlineData(".dashpresentation")]
    [InlineData(".dashtransform")]
    [InlineData(".dashpalette")]
    [InlineData(".dashlayout")]
    [InlineData(".dashcatalog")]
    [InlineData(".json")]
    [InlineData("")]
    public void Ignores_retired_module_types_and_everything_else(string extension)
    {
        Assert.False(DevSpecFileWatcherService.IsWatchedExtension(extension));
    }
}
