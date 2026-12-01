using System.Collections.Concurrent;
using DashSpec.Abstractions.Viz;
using DashSpec.Modeling.Core;
using DashSpec.Modeling.Parse;
using DashSpec.Modeling.Parse.Syntax;
using DashSpec.Modeling.Parse.Texts;
using Microsoft.AspNetCore.Components;

namespace DashSpec.Admin;

public sealed record AdminFieldSpec(
    string Id,
    string ControlKind,
    string Label,
    string Hint,
    IReadOnlyList<string> Options);

public sealed record AdminActionSpec(
    string Id,
    string Label,
    string Style);

public sealed record AdminSection(
    string Id,
    string Title,
    string Description,
    IReadOnlyList<AdminFieldSpec> Fields,
    IReadOnlyList<AdminActionSpec> Actions,
    string? EmbeddedReportUnit);

public sealed record AdminCompiledBook(
    string Title,
    string Subtitle,
    IReadOnlyList<AdminSection> Sections);

public static class AdminSectionCatalog
{
    public const string DefaultSectionId = "access";

    private static readonly Lazy<UnitGrammar.UnitEnvelope> RawSpecEnvelope = new(() =>
    {
        var asm = typeof(DashSpecRule).Assembly;
        using var stream = asm.GetManifestResourceStream("stdlib/admin/host_admin.ds")
            ?? throw new InvalidOperationException("Missing embedded resource stdlib/admin/host_admin.ds");
        using var reader = new StreamReader(stream);
        var tree = DashSpecSurfaceSyntax.parse(reader.ReadToEnd());
        return UnitGrammar.unwrap(DashSpecModuleKind.Documentation, tree.Root);
    });

    public static AdminCompiledBook BuildBook(SurfaceTextCatalog texts)
    {
        var env = RawSpecEnvelope.Value;
        string ResolveText(string? key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                return "";
            }
            var clean = Construct.unquote(key.Trim());
            return string.IsNullOrWhiteSpace(clean) || clean == "-" ? "" : texts[clean];
        }

        string? TryGetProp(UnitGrammar.ContainerView view, string propName) =>
            view.Properties.FirstOrDefault(p => string.Equals(p.Key.Trim(), propName, StringComparison.OrdinalIgnoreCase))?.ValueText;

        var bookTitle = TryGetProp(env.View, "title") is { } tRaw
            ? ResolveText(tRaw)
            : texts["admin.page.title"];
        var bookSubtitle = TryGetProp(env.View, "description") is { } dRaw
            ? ResolveText(dRaw)
            : texts["admin.page.subtitle"];

        var sections = new List<AdminSection>();
        foreach (var pageBlock in env.View.Blocks)
        {
            if (pageBlock.Opener is not DashSpecBlockOpener.Named namedPage ||
                !namedPage.keyword.IsPage)
            {
                continue;
            }

            var secId = namedPage.identifier.Trim();
            var pageView = UnitGrammar.view(pageBlock.Members);
            var secTitle = TryGetProp(pageView, "title") is { } st
                ? ResolveText(st)
                : secId;
            var secDesc = TryGetProp(pageView, "description") is { } sd
                ? ResolveText(sd)
                : "";
            var reportUnit = TryGetProp(pageView, "report") is { } rep
                ? Construct.unquote(rep.Trim())
                : null;

            var fields = new List<AdminFieldSpec>();
            if (pageView.TableRows.Length > 1)
            {
                var headers = pageView.TableRows[0].Cells.Select(h => Construct.unquote(h.Trim()).ToLowerInvariant()).ToArray();
                foreach (var row in pageView.TableRows.Skip(1))
                {
                    if (row.Cells.All(c => c.All(ch => ch == '-' || char.IsWhiteSpace(ch))))
                    {
                        continue;
                    }

                    string Cell(string col)
                    {
                        var idx = Array.IndexOf(headers, col);
                        return idx >= 0 && idx < row.Cells.Length ? Construct.unquote(row.Cells[idx].Trim()) : "";
                    }

                    var fieldId = Cell("id");
                    if (string.IsNullOrWhiteSpace(fieldId) || fieldId == "-")
                    {
                        continue;
                    }

                    var controlKind = Cell("control");
                    var label = ResolveText(Cell("label"));
                    var hint = ResolveText(Cell("hint"));
                    var rawOpts = Cell("options");
                    var options = DashSpec.Modeling.Parse.Lexing.DashSpecLexer.splitCommaValues(rawOpts);

                    fields.Add(new AdminFieldSpec(fieldId, controlKind, label, hint, options));
                }
            }

            var actions = new List<AdminActionSpec>();
            foreach (var actBlock in pageView.Blocks)
            {
                if (actBlock.Opener is not DashSpecBlockOpener.Named namedAct ||
                    namedAct.keyword is not DashSpecBlockKeyword.Other otherKw ||
                    !string.Equals(otherKw.name, "command", StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }

                var actId = namedAct.identifier.Trim();
                var actView = UnitGrammar.view(actBlock.Members);
                var actLabel = TryGetProp(actView, "label") is { } al
                    ? ResolveText(al)
                    : actId;
                var actStyle = TryGetProp(actView, "style") is { } ast
                    ? Construct.unquote(ast.Trim())
                    : "primary";
                actions.Add(new AdminActionSpec(actId, actLabel, actStyle));
            }

            sections.Add(new AdminSection(secId, secTitle, secDesc, fields, actions, reportUnit));
        }

        return new AdminCompiledBook(bookTitle, bookSubtitle, sections);
    }

    public static bool TryResolve(AdminCompiledBook book, string? sectionId, out AdminSection section)
    {
        var id = string.IsNullOrWhiteSpace(sectionId) ? DefaultSectionId : sectionId.Trim();
        foreach (var item in book.Sections)
        {
            if (string.Equals(item.Id, id, StringComparison.OrdinalIgnoreCase))
            {
                section = item;
                return true;
            }
        }

        section = book.Sections[0];
        return false;
    }
}

public sealed record AdminExternalLink(string Id, string Label, string Url, string Target, bool Topbar, bool Settings);

public interface IAdminSettingsGateway
{
    void LoadValues(
        IDictionary<string, string> values,
        ISet<string> configuredSecrets,
        string webhookUrl,
        out IReadOnlyList<AdminExternalLink> links);

    Task<string> ExecuteActionAsync(
        string actionId,
        IDictionary<string, string> values,
        ISet<string> configuredSecrets,
        SurfaceTextCatalog texts);

    (string? SpecText, string? SpecPath) GetSelfMonitoringSpec();
}

public sealed class AdminRenderContext
{
    public required SurfaceTextCatalog Texts { get; init; }
    public required AdminCompiledBook Book { get; init; }
    public required AdminSection ActiveSection { get; init; }
    public required IDictionary<string, string> Values { get; init; }
    public required ISet<string> ConfiguredSecrets { get; init; }
    public required IReadOnlyList<AdminExternalLink> RuntimeLinks { get; init; }
    public required string? Message { get; init; }
    public required string? Error { get; init; }
    public required bool Busy { get; init; }
    public required IReadOnlyList<ViewerTheme> Themes { get; init; }
    public required string DefaultThemeToken { get; init; }
    public required EventCallback<string> OnExecuteAction { get; init; }
    public required RenderFragment? MonitoringReportFragment { get; init; }
}

public sealed record AdminRendererRegistration(string StackName, Type ComponentType);

public interface IAdminRendererRegistry
{
    void RegisterRenderer(string stackName, Type componentType);

    Type? ResolveRenderer(string? stackName);
}

public sealed class AdminRendererRegistry : IAdminRendererRegistry
{
    private readonly ConcurrentDictionary<string, Type> _byStack = new(StringComparer.OrdinalIgnoreCase);

    public AdminRendererRegistry(IEnumerable<AdminRendererRegistration>? registrations = null)
    {
        if (registrations is not null)
        {
            foreach (var reg in registrations)
            {
                RegisterRenderer(reg.StackName, reg.ComponentType);
            }
        }
    }

    public void RegisterRenderer(string stackName, Type componentType)
    {
        if (!string.IsNullOrWhiteSpace(stackName) && componentType is not null)
        {
            _byStack[stackName.Trim()] = componentType;
        }
    }

    public Type? ResolveRenderer(string? stackName)
    {
        var key = string.IsNullOrWhiteSpace(stackName) ? "selfmade" : stackName.Trim();
        if (_byStack.TryGetValue(key, out var found))
        {
            return found;
        }

        if (_byStack.TryGetValue("selfmade", out var fallback))
        {
            return fallback;
        }

        return _byStack.Values.FirstOrDefault();
    }
}
