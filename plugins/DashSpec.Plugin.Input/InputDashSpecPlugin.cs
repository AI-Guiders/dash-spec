using DashSpec.Abstractions.Plugins;
using DashSpec.Modeling.Parse;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FSharp.Collections;
using Microsoft.FSharp.Core;

namespace DashSpec.Plugin.Input;

/// <summary>
/// Adds the module kind <c>input</c> (dash/input/input-module): a report-shaped module whose flow can end in a
/// data sink. It is trusted-only — accepted from built-in modules, never from a report directory or Git — so a
/// report that arrives from outside cannot write to a sink.
/// </summary>
public sealed class InputDashSpecPlugin : IDashSpecPlugin
{
    public const string KindKeyword = "input";

    public string Id => "input";

    public string DisplayName => "Input modules";

    public PluginTier Tier => PluginTier.Core;

    public InputDashSpecPlugin()
    {
        UnitProjector.declare(new UnitKind<string>(
            KindKeyword,
            FSharpOption<string>.None,
            UnitCompileRole.Consumer,
            UnitShape.Section,
            trustedOnly: true,
            FuncConvert.FromFunc<UnitGrammar.UnitEnvelope, string>(env => env.Id),
            FSharpList<Tuple<string, string>>.Empty));
    }

    public void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
    }

    public void RegisterContributors(IDashSpecContributorRegistry registry)
    {
    }
}