module DashSpec.Modeling.Parse.Tests.FcsTextBoundaryAnalyzerTests

open System
open System.Collections.Generic
open System.IO
open AIGuiders.Platform.Execution.Ide.Session
open AIGuiders.Platform.Execution.Language.Adapters.Fcs
open AIGuiders.Platform.Modeling.Ide.Session
open AIGuiders.Platform.Modeling.Language.Adapters.Fcs
open AIGuiders.Platform.Modeling.Paths
open FSharp.Compiler.CodeAnalysis
open FSharp.Compiler.Syntax
open FSharp.Compiler.Text
open Xunit

/// <summary>
/// FCS (F# Compiler Service) syntax-tree guard enforcing the "text only at input (Lexer)
/// and output (Printer/Emitter)" invariant over the compiled <c>SolutionGraph</c> and
/// <c>DotNetProjectTopologyRow.SourceFiles</c> from <see cref="DotNetSlnxGraphSources"/>
/// (language/syntax/unified-graph-pipeline-and-typed-ast, language/syntax/inductive-operator-composition, DASHSPEC-ADR-0142, DASHSPEC-ADR-0143).
/// </summary>
module FcsSyntaxBoundaryGuard =

    let private checker = FSharpChecker.Create(keepAssemblyContents = false)
    let private sourceReader = FcsWorkspaceIoSource() :> IFcsSourceTextSource

    let private forbiddenMethods =
        HashSet<string>(
            [| "Split"; "Substring"; "Replace"; "Regex"; "IndexOf"; "LastIndexOf"; "IndexOfAny"; "Remove" |],
            StringComparer.Ordinal)

    let private findSlnxPath () =
        let mutable dir = DirectoryInfo(AppContext.BaseDirectory)
        while not (isNull dir) && not (File.Exists(Path.Combine(dir.FullName, "DashSpec.slnx"))) do
            dir <- dir.Parent
        if isNull dir then
            failwith "DashSpec.slnx not found upward from test bin"
        Path.Combine(dir.FullName, "DashSpec.slnx")

    let private checkIdent (logicalPath: string) (ident: string) (r: range) (violations: ResizeArray<string>) =
        if forbiddenMethods.Contains ident then
            violations.Add(
                $"{logicalPath}({r.StartLine},{r.StartColumn + 1}): DSPEC040 — forbidden string/regex surgery call '{ident}' in F# AST layer (text only at Lexer input and Printer/Emitter output).")

    let private checkDotGetProperty (logicalPath: string) (ident: string) (r: range) (violations: ResizeArray<string>) =
        checkIdent logicalPath ident r violations
        if String.Equals(ident, "Key", StringComparison.Ordinal) then
            violations.Add(
                $"{logicalPath}({r.StartLine},{r.StartColumn + 1}): DSPEC043 — direct '.Key' string property access is forbidden in F# AST layer; match on typed 'KeyPath' (DotSyntax) or use PropertySchemas / Construct.")

    let rec private walkExpr (logicalPath: string) (expr: SynExpr) (violations: ResizeArray<string>) =
        match expr with
        | SynExpr.Ident(ident) ->
            checkIdent logicalPath ident.idText ident.idRange violations
        | SynExpr.LongIdent(_, longDotId, _, _) ->
            for id in longDotId.LongIdent do
                checkIdent logicalPath id.idText id.idRange violations
        | SynExpr.DotGet(inner, _, longDotId, _) ->
            walkExpr logicalPath inner violations
            for id in longDotId.LongIdent do
                checkDotGetProperty logicalPath id.idText id.idRange violations
        | SynExpr.App(_, _, funcExpr, argExpr, _) ->
            walkExpr logicalPath funcExpr violations
            walkExpr logicalPath argExpr violations
        | SynExpr.Paren(inner, _, _, _)
        | SynExpr.ArrayOrListComputed(_, inner, _)
        | SynExpr.Typed(inner, _, _)
        | SynExpr.Upcast(inner, _, _)
        | SynExpr.Downcast(inner, _, _)
        | SynExpr.InferredUpcast(inner, _)
        | SynExpr.InferredDowncast(inner, _)
        | SynExpr.AddressOf(_, inner, _, _)
        | SynExpr.Do(inner, _)
        | SynExpr.Assert(inner, _)
        | SynExpr.Lazy(inner, _) ->
            walkExpr logicalPath inner violations
        | SynExpr.Lambda(body = body) ->
            walkExpr logicalPath body violations
        | SynExpr.LetOrUse({ Bindings = bindings; Body = body }) ->
            for b in bindings do
                walkBinding logicalPath b violations
            walkExpr logicalPath body violations
        | SynExpr.Sequential(_, _, e1, e2, _, _)
        | SynExpr.While(_, e1, e2, _)
        | SynExpr.ForEach(enumExpr = e1; bodyExpr = e2)
        | SynExpr.DotSet(targetExpr = e1; rhsExpr = e2) ->
            walkExpr logicalPath e1 violations
            walkExpr logicalPath e2 violations
        | SynExpr.For(identBody = startExpr; toBody = toExpr; doBody = bodyExpr) ->
            walkExpr logicalPath startExpr violations
            walkExpr logicalPath toExpr violations
            walkExpr logicalPath bodyExpr violations
        | SynExpr.IfThenElse(ifExpr = cond; thenExpr = thenExpr; elseExpr = elseExprOpt) ->
            walkExpr logicalPath cond violations
            walkExpr logicalPath thenExpr violations
            match elseExprOpt with
            | Some elseExpr -> walkExpr logicalPath elseExpr violations
            | None -> ()
        | SynExpr.Match(expr = matchExpr; clauses = clauses)
        | SynExpr.MatchBang(expr = matchExpr; clauses = clauses) ->
            walkExpr logicalPath matchExpr violations
            for SynMatchClause(whenExpr = whenExprOpt; resultExpr = resultExpr) in clauses do
                match whenExprOpt with
                | Some w -> walkExpr logicalPath w violations
                | None -> ()
                walkExpr logicalPath resultExpr violations
        | SynExpr.MatchLambda(_, _, clauses, _, _) ->
            for SynMatchClause(whenExpr = whenExprOpt; resultExpr = resultExpr) in clauses do
                match whenExprOpt with
                | Some w -> walkExpr logicalPath w violations
                | None -> ()
                walkExpr logicalPath resultExpr violations
        | SynExpr.Tuple(_, exprs, _, _)
        | SynExpr.ArrayOrList(_, exprs, _) ->
            for e in exprs do
                walkExpr logicalPath e violations
        | SynExpr.Record(_, copyInfoOpt, fields, _) ->
            match copyInfoOpt with
            | Some(copyExpr, _) -> walkExpr logicalPath copyExpr violations
            | None -> ()
            for SynExprRecordField(expr = exprOpt) in fields do
                match exprOpt with
                | Some e -> walkExpr logicalPath e violations
                | None -> ()
        | SynExpr.New(_, _, argExpr, _) ->
            walkExpr logicalPath argExpr violations
        | SynExpr.TryWith(tryExpr = tryExpr; withCases = withCases) ->
            walkExpr logicalPath tryExpr violations
            for SynMatchClause(whenExpr = whenExprOpt; resultExpr = resultExpr) in withCases do
                match whenExprOpt with
                | Some w -> walkExpr logicalPath w violations
                | None -> ()
                walkExpr logicalPath resultExpr violations
        | SynExpr.TryFinally(tryExpr = tryExpr; finallyExpr = finallyExpr) ->
            walkExpr logicalPath tryExpr violations
            walkExpr logicalPath finallyExpr violations
        | SynExpr.InterpolatedString(contents = parts) ->
            for part in parts do
                match part with
                | SynInterpolatedStringPart.FillExpr(fillExpr, _) ->
                    walkExpr logicalPath fillExpr violations
                | _ -> ()
        | _ -> ()

    and private walkBinding (logicalPath: string) (binding: SynBinding) (violations: ResizeArray<string>) =
        let (SynBinding(expr = expr)) = binding
        walkExpr logicalPath expr violations

    let private walkMemberDefn (logicalPath: string) (memberDefn: SynMemberDefn) (violations: ResizeArray<string>) =
        match memberDefn with
        | SynMemberDefn.Member(memberDefn = binding) ->
            walkBinding logicalPath binding violations
        | SynMemberDefn.LetBindings(bindings = bindings) ->
            for b in bindings do
                walkBinding logicalPath b violations
        | SynMemberDefn.GetSetMember(memberDefnForGet = getOpt; memberDefnForSet = setOpt) ->
            match getOpt with
            | Some g -> walkBinding logicalPath g violations
            | None -> ()
            match setOpt with
            | Some s -> walkBinding logicalPath s violations
            | None -> ()
        | _ -> ()

    let private walkTypeDefn (logicalPath: string) (typeDefn: SynTypeDefn) (violations: ResizeArray<string>) =
        let (SynTypeDefn(typeRepr = repr; members = members; implicitConstructor = implicitCtorOpt)) = typeDefn
        match implicitCtorOpt with
        | Some ctor -> walkMemberDefn logicalPath ctor violations
        | None -> ()
        match repr with
        | SynTypeDefnRepr.ObjectModel(members = objMembers) ->
            for m in objMembers do
                walkMemberDefn logicalPath m violations
        | _ -> ()
        for m in members do
            walkMemberDefn logicalPath m violations

    let rec private walkDecl (logicalPath: string) (decl: SynModuleDecl) (violations: ResizeArray<string>) =
        match decl with
        | SynModuleDecl.Let(bindings = bindings) ->
            for b in bindings do
                walkBinding logicalPath b violations
        | SynModuleDecl.NestedModule(decls = decls) ->
            for nested in decls do
                walkDecl logicalPath nested violations
        | SynModuleDecl.Types(typeDefns = typeDefns) ->
            for td in typeDefns do
                walkTypeDefn logicalPath td violations
        | SynModuleDecl.Expr(expr = expr) ->
            walkExpr logicalPath expr violations
        | _ -> ()

    let private isEnforcedCompileUnit (projectLogicalPath: LogicalPath) : bool =
        projectLogicalPath.StartsWith(LogicalPath.Create("Syntax"))
        || projectLogicalPath.StartsWith(LogicalPath.Create("Formatting"))

    [<Fact>]
    let ``Syntax and Formatting layers FSharp AST contain zero string or regex surgery calls`` () =
        let slnxPath = findSlnxPath ()
        let topology = DotNetSlnxGraphSources.LoadTopology slnxPath
        let parseProjectRow =
            topology.Rows
            |> List.find (fun r -> r.Entry.AbsolutePath.EndsWith("DashSpec.Modeling.Parse.fsproj", StringComparison.OrdinalIgnoreCase))

        let projectDir = Path.GetDirectoryName parseProjectRow.Entry.AbsolutePath
        let enforcedFiles =
            parseProjectRow.SourceFiles
            |> List.choose (fun sourceFile ->
                let relToProject = LogicalPath.Create(Path.GetRelativePath(projectDir, sourceFile))
                if isEnforcedCompileUnit relToProject then
                    Some(sourceFile, relToProject.Value)
                else
                    None)

        Assert.NotEmpty enforcedFiles

        let violations = ResizeArray<string>()
        for sourceFile, logicalPath in enforcedFiles do
            match sourceReader.TryRead sourceFile with
            | None -> failwith $"Failed to read F# compile item '{sourceFile}' via IFcsSourceTextSource"
            | Some text ->
                let sourceText = SourceText.ofString text
                let parsingOptions, _ = checker.GetParsingOptionsFromCommandLineArgs([ sourceFile ])
                let parseResults = checker.ParseFile(sourceFile, sourceText, parsingOptions) |> Async.RunSynchronously
                match parseResults.ParseTree with
                | ParsedInput.ImplFile(ParsedImplFileInput(contents = modules)) ->
                    for SynModuleOrNamespace(decls = decls) in modules do
                        for decl in decls do
                            walkDecl logicalPath decl violations
                | _ -> ()

        Assert.True(violations.Count = 0, String.Join(Environment.NewLine, violations))
