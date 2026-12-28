namespace DashSpec.Modeling.Parse.Document

open System
open System.Collections.Generic
open System.IO
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Import
open DashSpec.Modeling.Parse.Lexing
open DashSpec.Modeling.Parse.Project

/// <summary>Bind phase for module <c>import</c> directives (language/document/import-namespaces).</summary>
module ModuleImportResolver =

    let private validateImports (imports: IReadOnlyList<ModuleImportDirective>) =
        let seen = HashSet<string>(StringComparer.OrdinalIgnoreCase)

        for directive in imports do
            let key = $"{ImportKindRegistry.keyword directive.Kind}|{directive.Namespace}"

            if not (seen.Add key) then
                raise (
                    DashSpecParseException(
                        $"Duplicate import of {ImportKindRegistry.keyword directive.Kind} from '{directive.Namespace}'."
                    )
                )

    let warnMissingNamespace (diagnostics: ResizeArray<DashSpecDiagnostic>) =
        diagnostics.Add(
            DashSpecDiagnostic.create
                0
                0
                0
                0
                "Module omits 'namespace'; path-derived namespaces are deprecated (language/document/import-namespaces)."
                DashSpecDiagnosticSeverity.Warning
        )

    /// <summary>
    /// Implicit imports (`.dsproj` <c>global import</c> lines, like C# ImplicitUsings):
    /// every module in the project sees these namespaces without a per-module import.
    /// Already-imported namespaces are skipped.
    /// </summary>
    let private appendImplicitImports
        (header: ModuleHeader)
        (specDirectory: string option)
        =
        match specDirectory with
        | Some dir ->
            match DashSpecProjectLocator.tryFindConfig (Some dir) with
            | Some cfg when cfg.ImplicitImports.Count > 0 ->
                let headerKeys =
                    header.Imports
                    |> Seq.map (fun d -> $"{ImportKindRegistry.keyword d.Kind}|{d.Namespace}")
                    |> HashSet<string>

                cfg.ImplicitImports
                |> Seq.choose (fun imp ->
                    let kindOpt =
                        imp.ImportKind
                        |> Option.orElseWith (fun () -> imp.Kind |> Option.bind ImportKindRegistry.tryFindByKeyword)
                    let ns = imp.TargetPath.Text
                    match kindOpt with
                    | Some kind when not (String.IsNullOrWhiteSpace ns) ->
                        let key = $"{ImportKindRegistry.keyword kind}|{ns}"
                        if headerKeys.Add key then
                            Some
                                { Kind = kind
                                  Namespace = ns
                                  Alias = imp.Alias
                                  SourceOffset = imp.Span.Start }
                        else
                            None
                    | _ -> None)
                |> Seq.toList
            | _ -> []
        | None -> []

    /// <summary>Register imported units before report body parse (language/document/import-namespaces).</summary>
    let applyHeaderImports
        (header: ModuleHeader)
        (specDirectory: string option)
        (moduleKind: DocumentModuleKind)
        (includes: ModuleImportState)
        (diagnostics: ResizeArray<DashSpecDiagnostic>)
        =
        validateImports header.Imports

        let implicitImports = appendImplicitImports header specDirectory
        let allImports : IReadOnlyList<ModuleImportDirective> =
            if List.isEmpty implicitImports then header.Imports
            else implicitImports @ (header.Imports |> Seq.toList)

        if allImports.Count = 0 then ()
        else
            match specDirectory with
            | Some dir ->
                let index = UnitIndex.build dir

                // Phase 0 — resolve EVERY directive first: missing imports are loud
                // regardless of order, and the full unit list is known before any
                // unit registers.
                let resolvedUnits = ResizeArray<string * ImportKind option * string option>()

                // Group directives by (SourceOffset, Namespace) to detect whole-module `import alias = Namespace`
                let groupedCounts =
                    allImports
                    |> Seq.countBy (fun d -> d.SourceOffset, d.Namespace)
                    |> dict

                let wholeModuleMatched = HashSet<int * string>()

                for directive in allImports do
                    let keyword = ImportKindRegistry.keyword directive.Kind
                    let unitKeyword = ImportKindRegistry.moduleKeyword directive.Kind
                    let isWholeModuleWildcard =
                        directive.SourceOffset > 0
                        && groupedCounts.TryGetValue((directive.SourceOffset, directive.Namespace)) = (true, (ImportKindRegistry.allDefinitions ()).Length)

                    let entries =
                        index.FindForKind(directive.Namespace, keyword, unitKeyword)

                    if List.isEmpty entries then
                        if not isWholeModuleWildcard then
                            raise (
                                DashSpecParseException(
                                    $"No module found for import {keyword} from '{directive.Namespace}'.",
                                    directive.SourceOffset
                                )
                            )
                    else
                        wholeModuleMatched.Add((directive.SourceOffset, directive.Namespace)) |> ignore
                        let qualifier = directive.Alias
                        for entry in entries do
                            resolvedUnits.Add(entry.Path, Some directive.Kind, qualifier)

                        if directive.Kind = ImportKind.Flows then
                            let namespaceName = directive.Namespace
                            includes.RegisterFlowImportQualifier namespaceName

                            let lastSegment =
                                namespaceName.Split('.') |> Array.last

                            includes.RegisterFlowImportQualifier lastSegment

                            match directive.Alias with
                            | Some alias -> includes.RegisterFlowImportQualifier alias
                            | None -> ()

                for directive in allImports do
                    let isWholeModuleWildcard =
                        directive.SourceOffset > 0
                        && groupedCounts.TryGetValue((directive.SourceOffset, directive.Namespace)) = (true, (ImportKindRegistry.allDefinitions ()).Length)
                    if isWholeModuleWildcard && not (wholeModuleMatched.Contains((directive.SourceOffset, directive.Namespace))) then
                        raise (
                            DashSpecParseException(
                                $"No module found in namespace '{directive.Namespace}'.",
                                directive.SourceOffset
                            )
                        )

                // Phase 1+2 — the compiler owns the registration order: declarations
                // (presentations/types/palettes/tooltips/layouts) build the symbol
                // table first, consumers (diagrams/flows/sections) fold against it. The
                // author's directive order stops deciding visibility.
                UnitImport.registerUnitsInDependencyOrderWithQualifiers
                    (List.ofSeq resolvedUnits)
                    moduleKind
                    includes
            | _ ->
                raise (
                    DashSpecParseException(
                        "Module 'import' requires specDirectory (set via runtime manifest)."
                    )
                )

    let resolve (shell: ReportCompileContext) =
        if isNull (box shell) then invalidArg "shell" "Report compile context is required."

        validateImports shell.ModuleImports
