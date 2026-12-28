using DashSpec.Abstractions.Viewer;
using DashSpec.Execution.Runtime;
using Microsoft.AspNetCore.Components;

namespace DashSpec.Viz;

/// <summary>One view of a card's view switcher (presentation/filter/widget-role-contract — addressability: views-{cardId}).</summary>
public sealed record CardViewOption(string Id, string Label);

/// <summary>Typed parameter contract for stack-bound card chrome buttons (presentation/render-stack/stack-choice-and-theme-token).</summary>
public sealed class StackButtonContext
{
    public required string Label { get; init; }

    public bool Disabled { get; init; }

    public EventCallback Clicked { get; init; }

    /// <summary>Toggle buttons (aria-pressed); null — a plain button.</summary>
    public bool? Pressed { get; init; }

    /// <summary>The plugin's own glyph (svg) — the role declares WHAT the button does,
    /// the stack paints the button around it.</summary>
    public RenderFragment? Icon { get; init; }

    /// <summary>Automation handle (data-testid); null — the button stays anonymous.</summary>
    public string? TestId { get; init; }
}

/// <summary>Typed parameter contract for the stack-bound card view-switcher (presentation/render-stack/stack-choice-and-theme-token).</summary>
public sealed class StackViewSwitchContext
{
    public required IReadOnlyList<CardViewOption> Views { get; init; }

    public required string Active { get; init; }

    public EventCallback<string> ActiveChanged { get; init; }

    public bool Disabled { get; init; }

    public string AriaLabel { get; init; } = string.Empty;

    /// <summary>Prefix of the AI-facing data-testid surface: the popup items render in a body-level
    /// overlay and cannot borrow the wrapper's <c>views-{card id}</c>, so each item carries
    /// <c>{TestIdPrefix}-item-{view id}</c>.</summary>
    public string TestIdPrefix { get; init; } = "views";
}

/// <summary>Typed parameter contract for stack-bound sidebar navigation (presentation/render-stack/stack-choice-and-theme-token, render-stack.one-owner-per-surface).</summary>
public sealed class StackSidebarContext
{
    public IReadOnlyList<CatalogEntryDefinition> Entries { get; init; } = [];

    public IReadOnlyList<CatalogGroupDefinition> Groups { get; init; } = [];

    public string? ActiveEntryId { get; init; }

    public bool Busy { get; init; }

    public string SidebarLabel { get; init; } = string.Empty;

    public IReadOnlyList<SectionDefinition> Sections { get; init; } = [];

    public Func<SectionDefinition, string>? ResolveSectionLabel { get; init; }

    public string? ActiveSectionId { get; init; }

    /// <summary>Pages of the active section (section → page, language/report/author-navigation-surface); empty — no third level.</summary>
    public IReadOnlyList<ReportPageDefinition> Pages { get; init; } = [];

    public Func<ReportPageDefinition, string>? ResolvePageLabel { get; init; }

    public string? ActivePageId { get; init; }

    public ViewerMenuSectionsMode SectionsMode { get; init; } = ViewerMenuSectionsMode.All;

    public bool CollapseDuplicateSection { get; init; }

    public EventCallback<string> OnSelectEntry { get; init; }

    public EventCallback<string> OnSelectSection { get; init; }

    public EventCallback<string> OnSelectPage { get; init; }
}

/// <summary>Typed parameter contract for stack-bound horizontal section bar (presentation/render-stack/stack-choice-and-theme-token, render-stack.one-owner-per-surface).</summary>
public sealed class StackSectionBarContext
{
    public IReadOnlyList<SectionDefinition> Sections { get; init; } = [];

    public Func<SectionDefinition, string>? ResolveLabel { get; init; }

    public string? ActiveSectionId { get; init; }

    public bool Sticky { get; init; }

    public EventCallback<string> OnSelect { get; init; }
}

/// <summary>
/// Typed parameter contract for the stack-bound value controls (number with up/down, choice, flag).
/// The role declares WHAT is edited; the stack paints the control. An empty <see cref="Value"/> means
/// "not set" (the report's own value applies); <see cref="Changed"/> receives null to clear.
/// </summary>
/// <summary>One value of a choice setting and its label.</summary>
public sealed record StackChoice(string Value, string Label);

public sealed class StackValueInputContext
{
    public required string Label { get; init; }

    public string? Value { get; init; }

    public EventCallback<string?> Changed { get; init; }

    public int? Min { get; init; }

    public int? Max { get; init; }

    /// <summary>What a choice control offers: the value that is saved and the words the viewer reads.</summary>
    public IReadOnlyList<StackChoice> Options { get; init; } = [];

    /// <summary>Shown when no value is set (what the report itself says).</summary>
    public string? Placeholder { get; init; }

    public bool Disabled { get; init; }

    /// <summary>The caption is drawn by the form beside the control: the control draws only the value.</summary>
    public bool Captionless { get; init; }

    /// <summary>Optional unit of measurement shown inside the control (presentation/layout/form-field-slots).</summary>
    public string? Unit { get; init; }

    public string? TestId { get; init; }
}
