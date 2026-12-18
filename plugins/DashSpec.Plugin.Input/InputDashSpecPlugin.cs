using DashSpec.Abstractions.Plugins;
using DashSpec.Abstractions.Viz;
using DashSpec.Modeling.Parse;
using DashSpec.Plugin.Input.Components;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.FSharp.Collections;
using Microsoft.FSharp.Core;

namespace DashSpec.Plugin.Input;

/// <summary>
/// Input (dash/input/input-module): the report pipeline turned toward writing. The plugin brings everything a
/// settings screen needs: the module kind <c>input</c>, the data family <c>form</c> that edits a data sink with
/// the stack's controls, the data family <c>preview</c> that shows the report's own card, and a renderer for
/// each. The kinds are trusted-only — accepted from built-in modules, never from a report directory or Git —
/// so a report that arrives from outside cannot write to a sink.
/// </summary>
public sealed class InputDashSpecPlugin : VizDashSpecPluginBase
{
    public const string KindKeyword = "input";
    public const string FormRendererIdValue = "input_form";
    public const string PreviewRendererIdValue = "input_preview";

    /// <summary>Logical path of the plugin's built-in module the «My view» Control Center section shows.</summary>
    public const string MyViewModule = "stdlib/input/my_view.ds";

    public override string Id => "input";

    public override string DisplayName => "Input modules";

    protected override string RendererId => FormRendererIdValue;

    protected override string RendererDisplayName => "Form";

    protected override Type CardVizComponentType => typeof(FormCardViz);

    protected override Type? PluginHeadComponentType => typeof(InputHead);

    public InputDashSpecPlugin()
    {
        FormFamily.Declare();
        PreviewFamily.Declare();
        UnitProjector.declare(ModuleKind());
    }

    public override void ConfigureServices(IServiceCollection services, IConfiguration configuration)
    {
        base.ConfigureServices(services, configuration);
        services.AddSingleton<IVizPlugin>(new PreviewRenderer());
    }

    public override void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        base.RegisterContributors(registry);
        registry.AddDiagramKind(Kind(Id, FormFamily.KindId, FormFamily.Id, "target"));
        registry.AddVizRenderer(new VizRendererDescriptor(Id, PreviewRendererIdValue, "Preview"));
        registry.RegisterCardVizComponent(PreviewRendererIdValue, typeof(PreviewCardViz));
        registry.AddDiagramKind(Kind(Id, PreviewFamily.KindId, PreviewFamily.Id, "kind"));

        // The viewer's settings screen is a built-in input module, not a component (dash/input/input-module).
        registry.AddControlCenterSection(new ControlCenterSectionDescriptor(
            Id,
            "my-view",
            "My view",
            "How diagrams look to you, by diagram type (stored in this browser only)",
            MyViewModule));
    }

    protected override IVizPlugin CreateBackend() => new FormRenderer();

    private static DiagramKindContributorDescriptor Kind(
        string pluginId,
        string kindId,
        string familyId,
        params string[] properties) =>
        new(pluginId, kindId, familyId, SupportsTopLimit: false, BindingProperties: properties);

    private static UnitKind<string> ModuleKind() => new(
        KindKeyword,
        FSharpOption<string>.None,
        UnitCompileRole.Consumer,
        UnitShape.Dashboard,
        trustedOnly: true,
        FuncConvert.FromFunc<UnitGrammar.UnitEnvelope, string>(env => env.Id),
        FSharpList<Tuple<string, string>>.Empty);

    private sealed class FormRenderer : IVizPlugin
    {
        public string Id => FormRendererIdValue;

        public IReadOnlyList<string> Families { get; } = [FormFamily.Id];
    }

    private sealed class PreviewRenderer : IVizPlugin
    {
        public string Id => PreviewRendererIdValue;

        public IReadOnlyList<string> Families { get; } = [PreviewFamily.Id];
    }
}
