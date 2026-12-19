namespace DashSpec.Modeling.Parse.Diagram

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Lexing
open DashSpec.Modeling.Parse.Syntax

module DiagramParser =

    let private bannedTooltipPropertyKeys =
        set [ "tooltip"; "tooltip_time"; "tooltip_format"; "tooltip_split"; "tooltip_as" ]

    /// <summary>The block's body goes through the syntax parser once; its properties come from the tree
    /// (language/block-grammar/diagram-block-from-tree). An error keeps its rule and message, and its offset is moved
    /// into the source the body was cut from.</summary>
    let private projectFromTree
        (reader: TokenReader)
        (name: string)
        (schema: PropertySchemas.PropertySpec list)
        (allowExtension: bool)
        : Dictionary<string, string>
        =
        let body, start = BlockSyntax.takeBlockSource reader name
        let opener = $"diagram {name}\n"

        let intoSource (ex: DashSpec.Modeling.Core.DashSpecParseException) =
            let offset =
                if ex.SourceOffset.HasValue then Some(ex.SourceOffset.Value + start - opener.Length) else None
            raise (ex.Descriptor.CreateException(ex.Message, offset))

        let members =
            try
                match (DashSpecSurfaceSyntax.parse $"{opener}{body}\nend {name}").Root with
                | DashSpecAstNode.CompilationUnit cu ->
                    cu.Members
                    |> Array.tryPick (function
                        | DashSpecAstNode.BlockDeclaration b ->
                            // The classifier keeps the diagram kind out of the opener: `diagram <kind>` is an anonymous diagram block.
                            match b.Opener with
                            | DashSpecBlockOpener.Anonymous DashSpecBlockKeyword.Diagram
                            | DashSpecBlockOpener.Named(DashSpecBlockKeyword.Diagram, _) -> Some b.Members
                            | _ -> None
                        | _ -> None)
                    |> Option.defaultWith (fun () -> failwith $"The syntax parser did not read 'diagram {name}' as a block.")
                | _ -> failwith $"The syntax parser did not read 'diagram {name}' as a block."
            with :? DashSpec.Modeling.Core.DashSpecParseException as ex ->
                intoSource ex

        try PropertyBlockParser.projectPropertiesFromAst members schema $"diagram {name}" allowExtension
        with :? DashSpec.Modeling.Core.DashSpecParseException as ex ->
            intoSource ex

    let parseAfterKindIdent (reader: TokenReader) (name: string) =
        match DiagramKindRegistry.tryResolve name with
        | true, spec when name.Equals("table", StringComparison.OrdinalIgnoreCase) ->
            let properties, cols = TableDiagramParser.parseWithColumns reader
            TableColumnsBridge.attach
                { Kind = name; Properties = properties :> IReadOnlyDictionary<_, _>; UsePreset = None }
                cols
        | true, spec ->
            let properties =
                projectFromTree reader name (DiagramKindRegistry.getProperties name) spec.AllowExtensionProperties
            { Kind = name; Properties = properties :> IReadOnlyDictionary<_, _>; UsePreset = None }
        | false, _ ->
            let overrides =
                if reader.IsOnNewline() || reader.IsEof then
                    Dictionary<string, string>(StringComparer.OrdinalIgnoreCase) :> IReadOnlyDictionary<_, _>
                else
                    projectFromTree reader name (DiagramKindRegistry.allBindingProperties ()) true
                    :> IReadOnlyDictionary<_, _>
            { Kind = ""; Properties = overrides; UsePreset = Some name }

    let parse (reader: TokenReader) =
        let name = reader.ReadIdent()
        parseAfterKindIdent reader name
