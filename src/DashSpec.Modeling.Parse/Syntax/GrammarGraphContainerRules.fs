namespace DashSpec.Modeling.Parse.Syntax

open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Diagram

module internal GrammarGraphContainerRules =

    let private kw word detail = GrammarExpectation.Keyword(word, detail)

    let private schemaProps (specs: PropertySchemas.PropertySpec list) (ctx: string) =
        specs |> List.map (fun s -> GrammarExpectation.PropertyKey(s, ctx))

    let isFlowModuleScope (scope: GrammarScope) =
        let rec loop s =
            match s with
            | GrammarScope.Module(DashSpecModuleKind.Flow _) -> true
            | GrammarScope.Block(_, _, parent) -> loop parent
            | _ -> false
        loop scope

    /// Declarative table of valid statement starter tokens for each <see cref="DashSpecModuleKind"/>.
    let moduleStarters (kind: DashSpecModuleKind) : GrammarExpectation list =
        let modWord = DashSpecModuleKind.toKeyword kind
        let headerStarters =
            [ kw "namespace" "Module namespace"
              kw "import" "import <kind> from <Namespace>"
              kw "from" "from <Namespace> import <kind>"
              GrammarExpectation.ClosingKeyword modWord ]

        let bodyStarters =
            match kind with
            | DashSpecModuleKind.Dashboard
            | DashSpecModuleKind.Section ->
                [ kw "runtime" "Runtime manifest block"
                  kw "configuration" "Module configuration block"
                  kw "aliases" "Aliases block"
                  kw "extensions" "Module extensions block"
                  kw "connect" "Connect palette, flow, and layout"
                  kw "report" "Report body block" ]
            | DashSpecModuleKind.Flow _ ->
                [ kw "defaults" "Flow defaults block"
                  kw "source" "Flow data source"
                  kw "transformer" "Flow transformer"
                  kw "flow" "Nested subprocess flow"
                  GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredFlowNode ]
            | DashSpecModuleKind.Diagram ->
                [ kw "chrome" "Chart chrome preset"
                  kw "presentation" "Diagram presentation block"
                  GrammarExpectation.DiagramKindId ]
            | DashSpecModuleKind.Presentation ->
                (kw "use" "use <presentation_preset>")
                :: schemaProps (PropertySchemas.presentation ()) "presentation"
            | DashSpecModuleKind.Types ->
                [ kw "type" "Row type definition" ]
            | DashSpecModuleKind.Layout ->
                [ kw "scope" "scope host | toolbar | section | page | card"
                  kw "grid" "Grid layout block"
                  kw "group" "Group container"
                  kw "nest" "Nest container"
                  kw "hstack" "Horizontal slot stack"
                  kw "vstack" "Vertical slot stack"
                  kw "wide" "Wide breakpoint board"
                  kw "mid" "Mid breakpoint board"
                  kw "narrow" "Narrow breakpoint board" ]
            | DashSpecModuleKind.Host ->
                [ kw "catalog" "Catalog path"
                  kw "host" "Host settings block"
                  kw "configuration" "Host configuration block"
                  kw "presentation" "Host presentation block"
                  kw "menu" "Host menu policy block"
                  kw "links" "External links block"
                  kw "surfaces" "Visible host surfaces block" ]
            | DashSpecModuleKind.Catalog ->
                [ kw "default" "Default catalog entry id"
                  kw "group" "Catalog group block"
                  kw "entry" "Catalog entry declaration" ]
            | DashSpecModuleKind.Runtime ->
                [ kw "default" "Default provider id"
                  kw "bundle" "Active plugin bundle"
                  kw "plugins" "Enabled plugins list"
                  kw "provider" "Provider configuration block" ]
            | DashSpecModuleKind.Defaults ->
                (kw "use" "use <defaults_preset>")
                :: schemaProps PropertySchemas.configuration "defaults"
            | DashSpecModuleKind.Palette ->
                schemaProps PropertySchemas.palette "palette"
            | DashSpecModuleKind.Transform ->
                [ kw "locality" "Transform locality (database | runtime)"
                  kw "type_effect" "Transform type_effect"
                  kw "requires_block" "Whether parameter block is required"
                  kw "hint" "Parameter validation hint"
                  kw "param" "Transform parameter declaration" ]
            | DashSpecModuleKind.Tooltip ->
                [ kw "variables" "Tooltip variables block"
                  kw "template" "Tooltip template string" ]
            | DashSpecModuleKind.Texts ->
                [ kw "language" "Locale language tag" ]
            | DashSpecModuleKind.Project ->
                [ kw "host" "Project entry host module id (host = <id>)"
                  kw "source_roots" "Project source roots list"
                  kw "files" "Project included files globs"
                  kw "exclude" "Project excluded files globs"
                  kw "global" "Global implicit import modifier" ]
            | DashSpecModuleKind.Registry ->
                []
            | DashSpecModuleKind.Template ->
                [ kw "kind" "Template target kind (report | doc)"
                  kw "chrome" "Template chrome options block"
                  kw "wide" "Wide viewport layout board ([ tree:2 article:7 toc:2 ] or [ sidebar:1 main:5 ])"
                  kw "mid" "Mid viewport layout board"
                  kw "narrow" "Narrow viewport layout board"
                  kw "nest" "Nested slot container (e.g. nest main … end nest)"
                  kw "hstack" "Horizontal slot stack"
                  kw "vstack" "Vertical slot stack"
                  kw "scroll" "Scroll mode (independent | page)"
                  kw "article_style" "Article layout flow (prose | cards)"
                  kw "tree_width" "Left navigation tree width in px (doc)"
                  kw "toc_width" "Right On-This-Page outline width in px (doc)"
                  kw "sidebar_width" "Left report sidebar width in px (report)"
                  kw "breadcrumbs" "Show breadcrumb trail (true | false)"
                  kw "search" "Show symbol search box (true | false)"
                  kw "toc" "Show right On-This-Page outline (true | false)" ]
            | DashSpecModuleKind.Documentation ->
                [ kw "title" "Documentation book title"
                  kw "use" "use template <template_id>"
                  kw "template" "template = <template_id>"
                  kw "page" "Documentation chapter/page block"
                  kw "section" "Documentation section block" ]
            | DashSpecModuleKind.Hotkeys ->
                [ kw "notation" "Default gesture notation (auto | key-gesture | vim | neovim-kbd | emacs-kbd)"
                  kw "chord_root" "Keyboard chord root"
                  kw "hotkey" "hotkey <id> … end hotkey" ]
            | DashSpecModuleKind.Custom "commands" ->
                [ kw "planet" "Command planet id"
                  kw "flavor" "Command grammar flavor"
                  kw "chord_root" "Keyboard chord root"
                  kw "bindings" "Keyboard bindings table"
                  kw "phrases" "Command phrases table"
                  kw "commands" "Command aliases table" ]
            | DashSpecModuleKind.Custom _ ->
                []

        headerStarters @ bodyStarters

    /// Declarative table of valid statement starter tokens for each <see cref="DashSpecBlockKeyword"/>.
    let blockStarters (keyword: DashSpecBlockKeyword) (blockId: string option) (parent: GrammarScope) : GrammarExpectation list =
        let endName = DashSpecBlockKeyword.toEndName keyword
        let closeStarter = [ GrammarExpectation.ClosingKeyword endName ]

        let bodyStarters =
            match keyword with
            | DashSpecBlockKeyword.Connect ->
                [ kw "use" "use palette | flow"
                  kw "layout" "layout grid | board" ]
            | DashSpecBlockKeyword.Runtime ->
                schemaProps PropertySchemas.runtime "runtime"
            | DashSpecBlockKeyword.Configuration ->
                match parent with
                | GrammarScope.Module DashSpecModuleKind.Host ->
                    schemaProps PropertySchemas.hostConfiguration "host.configuration"
                | _ ->
                    schemaProps PropertySchemas.configuration "configuration"
            | DashSpecBlockKeyword.Report ->
                [ kw "title" "Report title"
                  kw "type" "Inline row type"
                  kw "standalone" "Standalone tab filters block"
                  kw "page" "Report page block"
                  kw "phase" "Report phase block"
                  kw "section" "Report section reference/block"
                  kw "commands" "Command aliases block"
                  kw "defaults" "Report defaults block"
                  kw "cards" "cards chrome block"
                  kw "filters" "Filters table or chrome"
                  kw "toolbar" "Toolbar placement block"
                  kw "layout" "Report layout grid"
                  kw "palette" "Report color palette"
                  kw "filter" "Filter declaration block"
                  kw "card" "Card declaration block"
                  kw "data" "data flow block"
                  kw "placement" "placement flow block"
                  kw "show" "show flow block"
                  kw "wire" "wire flow block"
                  kw "action" "action flow block" ]
            | DashSpecBlockKeyword.Page ->
                match parent with
                | GrammarScope.Module DashSpecModuleKind.Documentation ->
                    (kw "section" "Nested documentation section block")
                    :: schemaProps PropertySchemas.documentationPage "documentation.page"
                | _ ->
                    [ kw "title" "Page title"
                      kw "layout" "Page layout board"
                      kw "toolbar" "toolbar chrome"
                      kw "derive" "Usage date derive rule"
                      kw "bind" "bind display block"
                      kw "defaults" "Page filter defaults"
                      kw "filter" "Page filter declaration"
                      kw "phase" "Page phase block"
                      kw "card" "Page card declaration"
                      kw "data" "data flow block"
                      kw "placement" "placement flow block"
                      kw "show" "show flow block"
                      kw "wire" "wire flow block"
                      kw "action" "action flow block" ]
            | DashSpecBlockKeyword.Phase ->
                [ kw "card" "Phase card declaration"
                  kw "filter" "Phase filter declaration"
                  kw "layout" "Phase layout" ]
            | DashSpecBlockKeyword.Standalone ->
                [ kw "defaults" "Standalone filter defaults"
                  kw "filter" "Standalone filter declaration"
                  kw "toolbar" "Standalone toolbar"
                  kw "filters" "Standalone filters" ]
            | DashSpecBlockKeyword.Card ->
                [ kw "title" "Card title"
                  kw "chrome" "Card chrome block"
                  kw "when" "Conditional visibility"
                  kw "limits" "Card matrix limits"
                  kw "on" "on click interaction"
                  kw "use" "use <card_preset>"
                  kw "view" "Card view block"
                  kw "override" "Diagram override block"
                  kw "overrides" "Diagram overrides block"
                  kw "bind" "Card filter bindings"
                  kw "filters" "Card local filters chrome"
                  kw "diagram" "Bind diagram module"
                  kw "place" "Card grid placement"
                  kw "layout" "Card interior layout"
                  kw "legend" "Card legend block"
                  kw "presentation" "Card presentation block"
                  kw "inspect" "Card inspect block"
                  kw "tooltip" "Inline tooltip block"
                  kw "data" "data flow block"
                  kw "placement" "placement flow block"
                  kw "show" "show flow block"
                  kw "wire" "wire flow block"
                  kw "action" "action flow block" ]
            | DashSpecBlockKeyword.View
            | DashSpecBlockKeyword.Views ->
                [ kw "diagram" "Diagram reference"
                  kw "legend" "Legend block" ]
            | DashSpecBlockKeyword.Filter ->
                [ kw "bind" "bind field | date | top"
                  kw "show" "Filter UI display block"
                  kw "place" "Filter grid placement" ]
            | DashSpecBlockKeyword.Bind ->
                match parent with
                | GrammarScope.Block(DashSpecBlockKeyword.Filter, _, _) ->
                    schemaProps PropertySchemas.filterBindField "filter.bind"
                    @ schemaProps PropertySchemas.filterBindDate "filter.bind"
                    @ schemaProps PropertySchemas.filterTop "filter.bind"
                | _ ->
                    [ GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredFilter ]
            | DashSpecBlockKeyword.Show ->
                schemaProps PropertySchemas.filterShow "filter.show"
            | DashSpecBlockKeyword.Presentation ->
                match parent with
                | GrammarScope.Module DashSpecModuleKind.Host ->
                    schemaProps PropertySchemas.hostPresentation "host.presentation"
                | _ ->
                    schemaProps (PropertySchemas.presentation ()) "presentation"
            | DashSpecBlockKeyword.Chrome ->
                match parent with
                | GrammarScope.Block(DashSpecBlockKeyword.Filters, _, _)
                | GrammarScope.Block(DashSpecBlockKeyword.Toolbar, _, _) ->
                    schemaProps PropertySchemas.filtersChrome "filters.chrome"
                | GrammarScope.Block(DashSpecBlockKeyword.Card, _, _) ->
                    schemaProps PropertySchemas.cardChrome "card.chrome"
                | GrammarScope.Block(DashSpecBlockKeyword.Cards, _, _) ->
                    schemaProps PropertySchemas.cardsChrome "cards.chrome"
                | GrammarScope.Module DashSpecModuleKind.Template ->
                    schemaProps PropertySchemas.templateChrome "template.chrome"
                | _ ->
                    (kw "use" "use <presentation_preset>")
                    :: schemaProps (PropertySchemas.presentation ()) "chrome"
            | DashSpecBlockKeyword.Defaults ->
                schemaProps PropertySchemas.configuration "defaults"
                @ [ kw "provider" "Default provider"
                    kw "time_zone" "Default time zone (utc | local)" ]
            | DashSpecBlockKeyword.Host ->
                schemaProps PropertySchemas.hostSettings "host"
            | DashSpecBlockKeyword.Menu ->
                schemaProps PropertySchemas.hostMenu "menu"
            | DashSpecBlockKeyword.Links ->
                [ kw "link" "Host link block" ]
            | DashSpecBlockKeyword.Link ->
                schemaProps PropertySchemas.hostLink "link"
            | DashSpecBlockKeyword.Surfaces ->
                [ kw "show" "show <surface1>, <surface2>" ]
            | DashSpecBlockKeyword.Source ->
                [ kw "use" "use provider <id|infer>"
                  kw "from" "from view | sql | xlsx"
                  kw "ports" "Source output ports block"
                  kw "time_zone" "Source time zone (utc | local)"
                  kw "provider" "Source provider id"
                  kw "on" "Join condition columns"
                  kw "left_key" "Left join key columns"
                  kw "right_key" "Right join key columns" ]
            | DashSpecBlockKeyword.Transformer ->
                [ kw "ports" "Transformer ports block"
                  kw "transform" "transform use <plugin>" ]
            | DashSpecBlockKeyword.Transform ->
                match blockId with
                | Some pluginId ->
                    match TransformDeclarations.tryFind pluginId with
                    | Some decl ->
                        decl.Params
                        |> List.map (fun p ->
                            GrammarExpectation.PropertyKey(
                                { Name = p.Key; ValueType = PropertySchemas.PropertyValueType.Scalar },
                                p.Hint))
                    | None -> []
                | None -> []
            | DashSpecBlockKeyword.Series ->
                schemaProps PropertySchemas.seriesTransform "series"
            | DashSpecBlockKeyword.Ports ->
                [ kw "input" "input stream|scalar <name>: <Type>"
                  kw "output" "output stream <name>: <Type>"
                  kw "param" "param <name>: <type>"
                  kw "default" "default input|output <port>" ]
            | DashSpecBlockKeyword.Type ->
                [ kw "optional" "Optional field modifier"
                  kw "string" "string field"
                  kw "int" "int field"
                  kw "decimal" "decimal field"
                  kw "float" "float field"
                  kw "bool" "bool field"
                  kw "date" "date field"
                  kw "datetime" "datetime field"
                  kw "array" "fixed array field" ]
            | DashSpecBlockKeyword.Flow ->
                if isFlowModuleScope parent then
                    [ kw "source" "Nested flow source"
                      kw "transformer" "Nested flow transformer"
                      GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredFlowNode ]
                else
                    [ GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredFilter
                      GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredFlowNode ]
            | DashSpecBlockKeyword.Layout
            | DashSpecBlockKeyword.Grid
            | DashSpecBlockKeyword.Group
            | DashSpecBlockKeyword.Nest
            | DashSpecBlockKeyword.VStack
            | DashSpecBlockKeyword.HStack
            | DashSpecBlockKeyword.Wide
            | DashSpecBlockKeyword.Mid
            | DashSpecBlockKeyword.Narrow ->
                [ kw "columns" "Grid column count"
                  kw "gap" "Grid gap"
                  kw "group" "Group container"
                  kw "nest" "Nest container"
                  kw "hstack" "Horizontal stack"
                  kw "vstack" "Vertical stack"
                  kw "wide" "Wide breakpoint"
                  kw "mid" "Mid breakpoint"
                  kw "narrow" "Narrow breakpoint"
                  kw "place" "Explicit placement"
                  GrammarExpectation.SymbolRef GrammarSymbolKind.DeclaredCard ]
            | DashSpecBlockKeyword.OnClick
            | DashSpecBlockKeyword.Click ->
                [ kw "set" "set <filter> from <field>"
                  kw "add" "add <filter> from <field> (<C-LMB> / sequential filter stacking)"
                  kw "focus" "focus <phase>"
                  kw "goto" "goto <page>"
                  kw "drill" "drill <slot>" ]
            | DashSpecBlockKeyword.Table ->
                schemaProps PropertySchemas.tableDiagram "diagram table"
            | DashSpecBlockKeyword.Columns ->
                [ kw "id" "Column field id"
                  kw "label" "Column header label"
                  kw "format" "Column value format"
                  kw "size" "Column width mode (content | header | cells | fill)"
                  kw "align" "Column alignment (left | center | right)"
                  kw "sorting" "Column sort direction (ASC | DESC)" ]
            | DashSpecBlockKeyword.Other name ->
                match name.ToLowerInvariant() with
                | "place" -> schemaProps PropertySchemas.placement "place"
                | "limits" -> schemaProps PropertySchemas.cardLimits "limits"
                | "legend" -> schemaProps PropertySchemas.legend "legend"
                | "section" ->
                    [ kw "title" "Section title"
                      kw "symbols" "symbols = units | transforms | presentations | types | monitoring | rules | workspace | all"
                      kw "role" "Filter units by role: declaration | consumer | root"
                      kw "locality" "Filter transforms by locality: database | runtime"
                      kw "severity" "Filter rules by severity: error | warning | info"
                      kw "kind" "Filter symbols by module/symbol kind"
                      kw "namespace" "Filter symbols by namespace prefix"
                      kw "group_by" "Group symbols by: role | locality | severity | kind | namespace | none"
                      kw "report" "Embed live .ds report entry"
                      kw "section" "Nested documentation section block" ]
                | _ ->
                    match DiagramKindRegistry.tryResolve name with
                    | true, spec -> schemaProps spec.Properties $"diagram {spec.Id}"
                    | false, _ -> []
            | DashSpecBlockKeyword.Tab ->
                match parent with
                | GrammarScope.Module DashSpecModuleKind.Documentation
                | GrammarScope.Block(_, _, GrammarScope.Module DashSpecModuleKind.Documentation) ->
                    [ kw "title" "Section title"
                      kw "symbols" "symbols = units | transforms | presentations | templates | types | hotkeys | monitoring | rules | workspace | all"
                      kw "role" "Filter units by role: declaration | consumer | root"
                      kw "locality" "Filter transforms by locality: database | runtime"
                      kw "severity" "Filter rules by severity: error | warning | info"
                      kw "kind" "Filter symbols by module/symbol kind"
                      kw "namespace" "Filter symbols by namespace prefix"
                      kw "group_by" "Group symbols by: role | locality | severity | kind | namespace | none"
                      kw "report" "Embed live .ds report entry"
                      kw "section" "Nested documentation section block" ]
                | _ -> []
            | _ -> []

        closeStarter @ bodyStarters

    let containerStarters (scope: GrammarScope) : GrammarExpectation list =
        match scope with
        | GrammarScope.Root ->
            [ kw "module" "Declare unit module" ]
        | GrammarScope.Module kind ->
            moduleStarters kind
        | GrammarScope.Block(keyword, blockId, parent) ->
            blockStarters keyword blockId parent
