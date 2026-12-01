using System.Collections.Concurrent;
using System.Net;
using System.Text;
using DashSpec.Modeling.Parse.Syntax;
using Markdig;
using Markdig.Extensions.Mathematics;
using Markdig.Renderers;
using Markdig.Renderers.Html;
using Markdig.Syntax;

namespace DashSpec.Execution.Parsing;

/// <summary>
/// Pluggable documentation markup &amp; fenced-block compiler registered into <see cref="DocMarkupBridge"/> (DASHSPEC-ADR-0143).
/// Compiles Markdown, LaTeX math (<c>$...$</c>, <c>$$...$$</c>, <c>```math</c>, <c>```latex</c>),
/// <c>```ds</c> syntax-highlighted code via <see cref="DashSpecSyntaxClassifier"/>, <c>```mermaid</c>,
/// and <c>```sql</c> / <c>```toml</c> / <c>```bash</c> blocks into HTML once at compilation time.
/// </summary>
public static partial class DashSpecDocMarkupCompiler
{
    public delegate string FencedBlockHandler(string tag, string code);

    private static readonly ConcurrentDictionary<string, FencedBlockHandler> FencedHandlers =
        new(StringComparer.OrdinalIgnoreCase);

    private static readonly MarkdownPipeline Pipeline = BuildPipeline();

    static DashSpecDocMarkupCompiler()
    {
        RegisterDefaultFencedHandlers();
    }

    public static void RegisterIntoBridge()
    {
        DocMarkupBridge.registerExternalCompiler(
            new DocMarkupBridge.ExternalCompilerDelegate(CompileToHtml));
    }

    /// <summary>
    /// Register or override a fenced code block notation handler (e.g. <c>math</c>, <c>latex</c>, <c>ds</c>, <c>mermaid</c>, <c>sql</c>).
    /// </summary>
    public static void RegisterFencedBlockHandler(string tag, FencedBlockHandler handler)
    {
        if (!string.IsNullOrWhiteSpace(tag) && handler is not null)
        {
            FencedHandlers[tag.Trim()] = handler;
        }
    }

    public static bool TryRenderFencedBlock(string tag, string code, out string html)
    {
        if (!string.IsNullOrWhiteSpace(tag) && FencedHandlers.TryGetValue(tag.Trim(), out var handler))
        {
            html = handler(tag.Trim(), code);
            return true;
        }

        html = string.Empty;
        return false;
    }

    public static string CompileToHtml(string? markdown)
    {
        if (string.IsNullOrWhiteSpace(markdown))
        {
            return string.Empty;
        }

        return Markdown.ToHtml(markdown, Pipeline).Trim();
    }

    private static void RegisterDefaultFencedHandlers()
    {
        // 1. LaTeX / KaTeX math blocks: ```math, ```latex, ```tex
        FencedBlockHandler mathHandler = static (_, code) =>
        {
            var trimmed = code.Trim();
            var encoded = WebUtility.HtmlEncode(trimmed);
            return $"""<div class="dox-math-block math" data-dox-math="display" data-testid="dox-math-block">$${encoded}$$</div>""";
        };
        RegisterFencedBlockHandler("math", mathHandler);
        RegisterFencedBlockHandler("latex", mathHandler);
        RegisterFencedBlockHandler("tex", mathHandler);
        RegisterFencedBlockHandler("katex", mathHandler);

        // 2. DashSpec grammar-highlighted code blocks: ```ds, ```dashspec
        FencedBlockHandler dsHandler = static (_, code) => RenderDashSpecCodeBlock(code);
        RegisterFencedBlockHandler("ds", dsHandler);
        RegisterFencedBlockHandler("dashspec", dsHandler);

        // 3. Mermaid flow/graph diagrams: ```mermaid
        RegisterFencedBlockHandler("mermaid", static (_, code) =>
        {
            var encoded = WebUtility.HtmlEncode(code.Trim());
            return $"""<div class="dox-fenced-block dox-mermaid-block" data-testid="dox-fenced-mermaid"><div class="dox-code-header"><span class="dox-code-lang">mermaid</span></div><pre class="mermaid">{encoded}</pre></div>""";
        });

        // 4. SQL / TOML / Bash / JSON blocks with language badge
        FencedBlockHandler badgedCodeHandler = static (tag, code) => RenderBadgedCodeBlock(tag.ToLowerInvariant(), code);
        RegisterFencedBlockHandler("sql", badgedCodeHandler);
        RegisterFencedBlockHandler("tsql", badgedCodeHandler);
        RegisterFencedBlockHandler("pgsql", badgedCodeHandler);
        RegisterFencedBlockHandler("toml", badgedCodeHandler);
        RegisterFencedBlockHandler("bash", badgedCodeHandler);
        RegisterFencedBlockHandler("sh", badgedCodeHandler);
        RegisterFencedBlockHandler("json", badgedCodeHandler);
    }

    public static string RenderDashSpecCodeBlock(string code) =>
        DashSpecAstPrinter.printHighlightedHtml(code);

    public static string RenderBadgedCodeBlock(string lang, string code)
    {
        var trimmed = code.Trim('\r', '\n');
        var encodedLang = WebUtility.HtmlEncode(lang);
        var encodedCode = WebUtility.HtmlEncode(trimmed);
        return $"""<div class="dox-fenced-block" data-testid="dox-fenced-{encodedLang}"><div class="dox-code-header"><span class="dox-code-lang">{encodedLang}</span></div><pre class="dox-pre"><code class="language-{encodedLang}">{encodedCode}</code></pre></div>""";
    }

    private static MarkdownPipeline BuildPipeline()
    {
        var builder = new MarkdownPipelineBuilder()
            .UseAdvancedExtensions()
            .UseMathematics();
        builder.Extensions.AddIfNotAlready<DashSpecDocMarkupExtension>();
        return builder.Build();
    }

    private sealed class DashSpecDocMarkupExtension : IMarkdownExtension
    {
        public void Setup(MarkdownPipelineBuilder pipeline)
        {
        }

        public void Setup(MarkdownPipeline pipeline, IMarkdownRenderer renderer)
        {
            if (renderer is not HtmlRenderer htmlRenderer)
            {
                return;
            }

            var defaultCodeRenderer = htmlRenderer.ObjectRenderers.FindExact<CodeBlockRenderer>();
            if (defaultCodeRenderer is not null)
            {
                htmlRenderer.ObjectRenderers.Remove(defaultCodeRenderer);
            }
            htmlRenderer.ObjectRenderers.Insert(0, new PluggableFencedCodeBlockRenderer(defaultCodeRenderer ?? new CodeBlockRenderer()));

            var defaultMathBlockRenderer = htmlRenderer.ObjectRenderers.FindExact<HtmlMathBlockRenderer>();
            if (defaultMathBlockRenderer is not null)
            {
                htmlRenderer.ObjectRenderers.Remove(defaultMathBlockRenderer);
            }
            htmlRenderer.ObjectRenderers.Add(new KaTeXMathBlockRenderer());

            var defaultMathInlineRenderer = htmlRenderer.ObjectRenderers.FindExact<HtmlMathInlineRenderer>();
            if (defaultMathInlineRenderer is not null)
            {
                htmlRenderer.ObjectRenderers.Remove(defaultMathInlineRenderer);
            }
            htmlRenderer.ObjectRenderers.Add(new KaTeXMathInlineRenderer());
        }
    }

    private sealed class PluggableFencedCodeBlockRenderer(CodeBlockRenderer fallback) : HtmlObjectRenderer<CodeBlock>
    {
        protected override void Write(HtmlRenderer renderer, CodeBlock obj)
        {
            if (obj is FencedCodeBlock fenced)
            {
                var info = fenced.Info?.Trim() ?? string.Empty;
                var code = ExtractCodeText(obj);
                if (!string.IsNullOrWhiteSpace(info))
                {
                    if (TryRenderFencedBlock(info, code, out var customHtml))
                    {
                        renderer.Write(customHtml);
                        renderer.EnsureLine();
                        return;
                    }

                    renderer.Write(RenderBadgedCodeBlock(info, code));
                    renderer.EnsureLine();
                    return;
                }
            }

            fallback.Write(renderer, obj);
        }

        private static string ExtractCodeText(LeafBlock block)
        {
            var lines = block.Lines;
            if (lines.Count == 0)
            {
                return string.Empty;
            }

            var sb = new StringBuilder();
            for (var i = 0; i < lines.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                }
                sb.Append(lines.Lines[i].Slice.ToString());
            }
            return sb.ToString();
        }
    }

    private sealed class KaTeXMathBlockRenderer : HtmlObjectRenderer<MathBlock>
    {
        protected override void Write(HtmlRenderer renderer, MathBlock obj)
        {
            var sb = new StringBuilder();
            for (var i = 0; i < obj.Lines.Count; i++)
            {
                if (i > 0)
                {
                    sb.Append('\n');
                }
                sb.Append(obj.Lines.Lines[i].Slice.ToString());
            }

            var latex = WebUtility.HtmlEncode(sb.ToString().Trim());
            renderer.Write($"""<div class="dox-math-block math" data-dox-math="display" data-testid="dox-math-block">$${latex}$$</div>""");
            renderer.EnsureLine();
        }
    }

    private sealed class KaTeXMathInlineRenderer : HtmlObjectRenderer<MathInline>
    {
        protected override void Write(HtmlRenderer renderer, MathInline obj)
        {
            var latex = WebUtility.HtmlEncode(obj.Content.ToString().Trim());
            renderer.Write($"""<span class="dox-math-inline math" data-dox-math="inline" data-testid="dox-math-inline">${latex}$</span>""");
        }
    }
}
