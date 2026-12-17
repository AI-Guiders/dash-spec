using DashSpec.Modeling.Parse;
using DashSpec.Plugin.Input;
using Xunit;

namespace DashSpec.Architecture.Tests;

/// <summary>dash/input/input-module: the module kind `input` comes from its plugin, is trusted-only and has the shape of a section.</summary>
public sealed class InputModuleKindTests
{
    [Fact]
    public void The_plugin_declares_input_as_a_trusted_only_section()
    {
        _ = new InputDashSpecPlugin();

        Assert.True(UnitProjector.isTrustedOnly(InputDashSpecPlugin.KindKeyword));
        Assert.Equal(UnitShape.Section, UnitProjector.shapeOf(InputDashSpecPlugin.KindKeyword));
    }
}