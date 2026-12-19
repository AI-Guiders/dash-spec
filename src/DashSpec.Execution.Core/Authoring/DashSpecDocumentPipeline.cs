using DashSpec.Modeling.Parse.Formatting;

namespace DashSpec.Execution.Authoring;

public static class DashSpecDocumentPipeline
{
    static readonly HashSet<string> DashSpecDocumentExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        // Units and shells (language/syntax/single-unit-file-type, language/document/one-language). `.sql` and `.toml` are repo assets that still get newline hygiene.
        ".ds", ".sql", ".toml",
    };

    public static EditorConfig.EditorConfigOptions ResolveOptions(string absoluteFilePath, string? searchRoot = null) =>
        EditorConfig.EditorConfigResolver.ResolveForFile(absoluteFilePath, searchRoot);

    public static bool SupportsDocumentPipeline(string absoluteFilePath) =>
        DashSpecDocumentExtensions.Contains(Path.GetExtension(absoluteFilePath));

    public static string Format(string text, string absoluteFilePath, string? searchRoot = null)
    {
        var options = ResolveOptions(absoluteFilePath, searchRoot);
        var normalized = Formatting.DashSpecTextHygiene.NormalizeNewlines(text);
        var formatted = IsDashSpecSurface(absoluteFilePath)
            ? FormatDashSpec(normalized, options)
            : normalized;
        return Formatting.DashSpecTextHygiene.Apply(formatted, options);
    }

    public static string PrepareForSave(string text, string absoluteFilePath, string? searchRoot = null)
    {
        if (!SupportsDocumentPipeline(absoluteFilePath))
        {
            return text;
        }

        var options = ResolveOptions(absoluteFilePath, searchRoot);
        var working = options.DashSpecFormatOnSave
            ? Format(text, absoluteFilePath, searchRoot)
            : Formatting.DashSpecTextHygiene.Apply(text, options);
        return working;
    }

    static string FormatDashSpec(string text, EditorConfig.EditorConfigOptions options) =>
        DashSpecBlockFormatter.format(
            text,
            new DashSpecFormatOptions
            {
                IndentStyle = options.IndentStyle,
                IndentSize = options.IndentSize,
                EndOfLine = options.EndOfLine,
                TrimTrailingWhitespace = options.TrimTrailingWhitespace,
                InsertFinalNewline = options.InsertFinalNewline,
                DashSpecFormatOnSave = options.DashSpecFormatOnSave,
                DashSpecMaxConsecutiveBlankLines = options.DashSpecMaxConsecutiveBlankLines,
                DashSpecIndentBlockBody = options.DashSpecIndentBlockBody,
                DashSpecPreserveBlankLineBeforeEnd = options.DashSpecPreserveBlankLineBeforeEnd,
                DashSpecBlankLineBetweenBlocks = options.DashSpecBlankLineBetweenBlocks,
            });

    static bool IsDashSpecSurface(string absoluteFilePath)
    {
        var ext = Path.GetExtension(absoluteFilePath);
        return ext.Equals(".ds", StringComparison.OrdinalIgnoreCase) ||
               ext.StartsWith(".dash", StringComparison.OrdinalIgnoreCase) ||
               ext.Equals(".catalog.gdl", StringComparison.OrdinalIgnoreCase);
    }
}
