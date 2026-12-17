using DashSpec.Abstractions.Viewer;
using Xunit;

namespace DashSpec.Core.Tests;

public sealed class ViewerPropertyInputTests
{
    [Fact]
    public void Integer_declares_a_number_input_with_bounds()
    {
        var d = ViewerPropertyDeclaration.Integer("visible_rows", 1, 500);

        Assert.Equal(ViewerInputKind.Number, d.Input);
        Assert.Equal(1, d.Min);
        Assert.Equal(500, d.Max);
    }

    [Fact]
    public void Choice_declares_its_options()
    {
        var d = ViewerPropertyDeclaration.Choice("density", "comfortable", "compact");

        Assert.Equal(ViewerInputKind.Choice, d.Input);
        Assert.Equal(["comfortable", "compact"], d.Options);
    }

    [Fact]
    public void Flag_declares_true_and_false()
    {
        var d = ViewerPropertyDeclaration.Flag("stacked");

        Assert.Equal(ViewerInputKind.Flag, d.Input);
        Assert.Equal(["true", "false"], d.Options);
    }
}
