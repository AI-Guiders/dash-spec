using DashSpec.Execution.Parsing;
using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>Plugin-declared presentation vocabulary (one knob, one owner): an unknown
/// property is a loud parse error until a plugin declares it via
/// registerPresentationProperties — the bridge the kernel feeds from active plugins.</summary>
public class PresentationVocabularyTests
{
    private const string PresentationWithKnob = """
        module presentation vocab_probe
        namespace Vocab.Probe

        lane_height = 42
        """;

    [Fact]
    public void Unknown_presentation_property_is_a_loud_parse_error()
    {
        var ex = Assert.Throws<DashSpecParseException>(
            () => DashSpecParser.ParsePresentationFileWithId(PresentationWithKnob, null));
        Assert.Contains("Unknown property 'lane_height'", ex.Message);
    }

    [Fact]
    public void Declared_plugin_property_parses()
    {
        DashSpec.Modeling.Parse.PropertySchemas.registerPresentationProperties(["lane_height"]);
        var (id, block) = DashSpecParser.ParsePresentationFileWithId(PresentationWithKnob, null);
        Assert.Equal("vocab_probe", id);
        Assert.Equal("42", block.Properties["lane_height"]);
        // Registry is process-wide by design (kernels only extend); the unique knob
        // name keeps this declaration from loosening other tests.
    }
}
