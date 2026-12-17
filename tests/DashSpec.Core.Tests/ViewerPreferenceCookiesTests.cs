using DashSpec.Execution.Runtime;
using Xunit;

namespace DashSpec.Core.Tests;

/// <summary>dash/presentation/viewer-local-overrides: one cookie per diagram kind/family, versioned compact value.</summary>
public sealed class ViewerPreferenceCookiesTests
{
    private static Dictionary<string, string> Values(params (string k, string v)[] items) =>
        items.ToDictionary(i => i.k, i => i.v, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void Values_round_trip()
    {
        var encoded = ViewerPreferenceCookies.Encode(Values(("visible_rows", "25"), ("color_scale", "heat map")));

        Assert.True(ViewerPreferenceCookies.TryDecode(encoded, out var decoded));
        Assert.Equal("25", decoded["visible_rows"]);
        Assert.Equal("heat map", decoded["color_scale"]);
    }

    [Fact]
    public void Separators_inside_values_survive()
    {
        var encoded = ViewerPreferenceCookies.Encode(Values(("colors", "a;b=c,d%e")));

        Assert.True(ViewerPreferenceCookies.TryDecode(encoded, out var decoded));
        Assert.Equal("a;b=c,d%e", decoded["colors"]);
    }

    [Fact]
    public void Encoded_value_is_cookie_safe()
    {
        var encoded = ViewerPreferenceCookies.Encode(Values(("colors", "a;b c,\"d\"")));

        Assert.DoesNotContain(';', encoded);
        Assert.DoesNotContain(' ', encoded);
        Assert.DoesNotContain(',', encoded);
        Assert.DoesNotContain('"', encoded);
    }

    [Theory]
    [InlineData("")]
    [InlineData("garbage")]
    [InlineData("v9|visible_rows=1")]
    [InlineData("v1|novalue")]
    public void Unreadable_or_unknown_version_is_not_decoded(string raw)
    {
        Assert.False(ViewerPreferenceCookies.TryDecode(raw, out var decoded));
        Assert.Empty(decoded);
    }

    [Fact]
    public void Cookie_name_carries_the_target_and_stays_safe()
    {
        var name = ViewerPreferenceCookies.Name("heatmap");

        Assert.StartsWith(ViewerPreferenceCookies.Prefix, name);
        Assert.Matches("^[A-Za-z0-9._-]+$", name);
        Assert.NotEqual(name, ViewerPreferenceCookies.Name("table"));
        Assert.Equal(name, ViewerPreferenceCookies.Name("heatmap"));
    }

    [Fact]
    public void Name_can_be_split_back_into_the_target()
    {
        Assert.True(ViewerPreferenceCookies.TryParseName(ViewerPreferenceCookies.Name("wind_rose"), out var target));
        Assert.Equal("wind_rose", target);
        Assert.False(ViewerPreferenceCookies.TryParseName("dashspec_color_scheme", out _));
        Assert.False(ViewerPreferenceCookies.TryParseName(ViewerPreferenceCookies.Prefix + "zz", out _));
    }

    [Fact]
    public void Oversize_value_is_reported_not_truncated()
    {
        Assert.False(ViewerPreferenceCookies.Fits(Values(("colors", new string('x', 5000)))));
        Assert.True(ViewerPreferenceCookies.Fits(Values(("visible_rows", "25"))));
    }

    [Fact]
    public void Empty_layer_means_no_cookie()
    {
        Assert.Equal(string.Empty, ViewerPreferenceCookies.Encode(Values()));
    }

    [Fact]
    public void Layers_are_collected_from_a_cookie_bag_by_target()
    {
        var bag = new Dictionary<string, string>
        {
            [ViewerPreferenceCookies.Name("heatmap")] = ViewerPreferenceCookies.Encode(Values(("visible_rows", "7"))),
            [ViewerPreferenceCookies.Name("table")] = ViewerPreferenceCookies.Encode(Values(("page_size", "50"))),
            ["dashspec_color_scheme"] = "dark",
            [ViewerPreferenceCookies.Prefix + "broken"] = "garbage",
        };

        var layers = ViewerPreferenceCookies.Collect(bag);

        Assert.Equal("7", layers["heatmap"]["visible_rows"]);
        Assert.Equal("50", layers["table"]["page_size"]);
        Assert.Equal(2, layers.Count);
    }
}
