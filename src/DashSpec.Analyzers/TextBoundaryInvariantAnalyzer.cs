using System;
using System.Collections.Immutable;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Diagnostics;

namespace DashSpec.Analyzers;

/// <summary>
/// language/syntax/unified-graph-pipeline-and-typed-ast / language/syntax/inductive-operator-composition / ADR-0142 / ADR-0143:
/// Enforces the "text only at input (Lexer) and output (Printer/Emitter)" invariant in C# compiler,
/// portal, admin, and surface code — forbids ad-hoc <c>string.Split</c>, <c>string.Substring</c>,
/// <c>string.Replace</c>, and <c>System.Text.RegularExpressions.Regex</c> outside explicit Lexer/Printer/Emitter boundaries.
/// </summary>
[DiagnosticAnalyzer(LanguageNames.CSharp)]
public sealed class TextBoundaryInvariantAnalyzer : DiagnosticAnalyzer
{
    public const string AdHocStringSurgeryId = "DSPEC040";
    public const string AdHocRegexSurgeryId = "DSPEC041";
    public const string DirectModuleParserBypassId = "DSPEC042";

    private static readonly DiagnosticDescriptor StringSurgeryRule = new(
        AdHocStringSurgeryId,
        "Ad-hoc string surgery (Split / Substring / Replace) is forbidden outside Lexer and Printer/Emitter boundaries",
        "'{0}' violates 'text only at input (Lexer) and output (Printer/Emitter)' in '{1}' — use typed AST/DU nodes (DotSyntax, LanguageObjectKind, LanguageObjectRef, PropertyValueSyntax) instead of string manipulation",
        "Architecture",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor RegexSurgeryRule = new(
        AdHocRegexSurgeryId,
        "Regex parsing/replacement is forbidden outside Lexer boundaries",
        "Regex usage in '{0}' violates 'text only at input (Lexer) and output (Printer/Emitter)' — tokenize in DashSpecLexer or use typed AST/Markdig extensions",
        "Architecture",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    private static readonly DiagnosticDescriptor DirectModuleParserRule = new(
        DirectModuleParserBypassId,
        "Direct *ModuleParser invocation is forbidden outside the unified UnitProjector / DashSpecParser kernel",
        "Direct call to '{0}' in '{1}' bypasses the unified module parser pipeline — use UnitProjector.project or UnitIndex instead",
        "Architecture",
        DiagnosticSeverity.Error,
        isEnabledByDefault: true);

    public override ImmutableArray<DiagnosticDescriptor> SupportedDiagnostics =>
        ImmutableArray.Create(StringSurgeryRule, RegexSurgeryRule, DirectModuleParserRule);

    public override void Initialize(AnalysisContext context)
    {
        context.ConfigureGeneratedCodeAnalysis(GeneratedCodeAnalysisFlags.None);
        context.EnableConcurrentExecution();
        context.RegisterSyntaxNodeAction(AnalyzeInvocation, SyntaxKind.InvocationExpression);
        context.RegisterSyntaxNodeAction(AnalyzeObjectCreation, SyntaxKind.ObjectCreationExpression);
        context.RegisterSyntaxNodeAction(AnalyzeElementAccess, SyntaxKind.ElementAccessExpression);
    }

    private static void AnalyzeElementAccess(SyntaxNodeAnalysisContext context)
    {
        var path = context.Node.SyntaxTree.FilePath;
        if (!IsEnforcedFile(path))
        {
            return;
        }

        if (context.Node is not ElementAccessExpressionSyntax elementAccess)
        {
            return;
        }

        var hasRangeArg = false;
        foreach (var arg in elementAccess.ArgumentList.Arguments)
        {
            if (arg.Expression is RangeExpressionSyntax)
            {
                hasRangeArg = true;
                break;
            }
        }

        if (!hasRangeArg)
        {
            return;
        }

        var exprType = context.SemanticModel.GetTypeInfo(elementAccess.Expression).Type;
        if (exprType?.SpecialType == SpecialType.System_String)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                StringSurgeryRule,
                elementAccess.GetLocation(),
                "string[range]",
                ShortFileName(path)));
        }
    }

    private static void AnalyzeInvocation(SyntaxNodeAnalysisContext context)
    {
        var path = context.Node.SyntaxTree.FilePath;
        if (!IsEnforcedFile(path))
        {
            return;
        }

        if (context.Node is not InvocationExpressionSyntax invocation)
        {
            return;
        }

        var methodName = invocation.Expression switch
        {
            MemberAccessExpressionSyntax memberAccess => memberAccess.Name.Identifier.ValueText,
            IdentifierNameSyntax id => id.Identifier.ValueText,
            _ => null,
        };

        if (methodName is null)
        {
            return;
        }

        if (invocation.Expression is MemberAccessExpressionSyntax ma &&
            ma.Expression is IdentifierNameSyntax targetType &&
            targetType.Identifier.ValueText.EndsWith("ModuleParser", StringComparison.Ordinal))
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DirectModuleParserRule,
                invocation.GetLocation(),
                $"{targetType.Identifier.ValueText}.{methodName}",
                ShortFileName(path)));
            return;
        }

        var invokedSymbol = context.SemanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
        if (invokedSymbol?.ContainingType?.Name.EndsWith("ModuleParser", StringComparison.Ordinal) == true)
        {
            context.ReportDiagnostic(Diagnostic.Create(
                DirectModuleParserRule,
                invocation.GetLocation(),
                $"{invokedSymbol.ContainingType.Name}.{invokedSymbol.Name}",
                ShortFileName(path)));
            return;
        }

        if (methodName is "Split" or "Substring" or "Replace" or "IndexOf" or "LastIndexOf" or "IndexOfAny" or "Remove")
        {
            var symbol = context.SemanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
            var containingType = symbol?.ContainingType;
            if (containingType?.SpecialType == SpecialType.System_String)
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    StringSurgeryRule,
                    invocation.GetLocation(),
                    $"string.{methodName}",
                    ShortFileName(path)));
                return;
            }

            if (containingType?.Name == "MemoryExtensions" &&
                containingType.ContainingNamespace?.ToDisplayString() == "System")
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    StringSurgeryRule,
                    invocation.GetLocation(),
                    $"ReadOnlySpan<char>.{methodName}",
                    ShortFileName(path)));
                return;
            }

            if (containingType?.Name == "Regex" &&
                containingType.ContainingNamespace?.ToDisplayString() == "System.Text.RegularExpressions")
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    RegexSurgeryRule,
                    invocation.GetLocation(),
                    ShortFileName(path)));
            }
        }
        else if (methodName is "IsMatch" or "Match" or "Matches")
        {
            var symbol = context.SemanticModel.GetSymbolInfo(invocation).Symbol as IMethodSymbol;
            var containingType = symbol?.ContainingType;
            if (containingType?.Name == "Regex" &&
                containingType.ContainingNamespace?.ToDisplayString() == "System.Text.RegularExpressions")
            {
                context.ReportDiagnostic(Diagnostic.Create(
                    RegexSurgeryRule,
                    invocation.GetLocation(),
                    ShortFileName(path)));
            }
        }
    }

    private static void AnalyzeObjectCreation(SyntaxNodeAnalysisContext context)
    {
        var path = context.Node.SyntaxTree.FilePath;
        if (!IsEnforcedFile(path))
        {
            return;
        }

        if (context.Node is not ObjectCreationExpressionSyntax creation)
        {
            return;
        }

        var symbol = context.SemanticModel.GetSymbolInfo(creation).Symbol as IMethodSymbol;
        var containingType = symbol?.ContainingType;
        if (containingType?.Name == "Regex" &&
            containingType.ContainingNamespace?.ToDisplayString() == "System.Text.RegularExpressions")
        {
            context.ReportDiagnostic(Diagnostic.Create(
                RegexSurgeryRule,
                creation.GetLocation(),
                ShortFileName(path)));
        }
    }

    internal static bool IsEnforcedFile(string? physicalPath) =>
        DashSpecLayerPaths.IsTextBoundaryInvariantEnforcedFile(physicalPath);

    private static string ShortFileName(string path)
    {
        var norm = LogicalPathCompat.Normalize(path);
        var idx = norm.LastIndexOf('/');
        return idx >= 0 ? norm.Substring(idx + 1) : norm;
    }
}
