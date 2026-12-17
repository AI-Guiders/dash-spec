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
/// settings screen needs: the module kind <c>input</c>, the data family <c>form</c> with its builder, and the
/// renderer that draws a form with the stack's controls. The kind is trusted-only — accepted from built-in
/// modules, never from a report directory or Git — so a report that arrives from outside cannot write to a sink.
/// </summary>
public sealed class InputDashSpecPlugin : VizDashSpecPluginBase
{
    public const string KindKeyword = "input";
    public const string RendererIdValue = "input_form";

    public override string Id => "input";

    public override string DisplayName => "Input modules";

    protected override string RendererId => RendererIdValue;

    protected override string RendererDisplayName => "Form";

    protected override Type CardVizComponentType => typeof(FormCardViz);

    protected override Type? PluginHeadComponentType => typeof(InputHead);

    public InputDashSpecPlugin()
    {
        FormFamily.Declare();
        UnitProjector.declare(ModuleKind());
    }

    public override void RegisterContributors(IDashSpecContributorRegistry registry)
    {
        base.RegisterContributors(registry);
        registry.AddDiagramKind(new DiagramKindContributorDescriptor(
            Id,
            FormFamily.KindId,
            FormFamily.Id,
            SupportsTopLimit: false,
            BindingProperties: []));
    }

    protected override IVizPlugin CreateBackend() => new FormRenderer();

    private static UnitKind<string> ModuleKind() => new(
        KindKeyword,
        FSharpOption<string>.None,
        UnitCompileRole.Consumer,
        UnitShape.Section,
        trustedOnly: true,
        FuncConvert.FromFunc<UnitGrammar.UnitEnvelope, string>(env => env.Id),
        FSharpList<Tuple<string, string>>.Empty);

    private sealed class FormRenderer : IVizPlugin
    {
        public string Id => RendererIdValue;

        public IReadOnlyList<string> Families { get; } = [FormFamily.Id];
    }
}
