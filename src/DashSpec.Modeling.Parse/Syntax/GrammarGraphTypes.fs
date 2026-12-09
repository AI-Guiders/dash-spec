namespace DashSpec.Modeling.Parse.Syntax

open DashSpec.Modeling.Parse

[<RequireQualifiedAccess>]
type GrammarScope =
    | Root
    | Module of kind: DashSpecModuleKind
    | Block of keyword: DashSpecBlockKeyword * blockId: string option * parent: GrammarScope

[<RequireQualifiedAccess>]
type GrammarSymbolKind =
    | UnitOfKind of unitKeyword: string
    | Namespace
    | RowType
    | DeclaredFilter
    | DeclaredCard
    | DeclaredFlowNode
    | DeclaredPort of role: PortDeclRole

[<RequireQualifiedAccess>]
type GrammarExpectation =
    | Keyword of word: string * detail: string
    | PropertyKey of spec: PropertySchemas.PropertySpec * context: string
    | ClosingKeyword of word: string
    | UnitKindKeyword
    | ImportKindKeyword
    | TransformPluginId
    | DiagramKindId
    | SymbolRef of kind: GrammarSymbolKind
    | ValueDomain of propertyKey: string * values: string list

type GrammarQueryResult =
    { Scope: GrammarScope
      EnclosingBlock: BlockDeclarationSyntax option
      Prefix: string
      Expectations: GrammarExpectation list }
