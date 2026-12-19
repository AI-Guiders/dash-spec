namespace DashSpec.Modeling.Parse.DataFlow

open DashSpec.Modeling.Core

type SourceFromKind =
    | View
    | SqlQuery
    | SqlFile
    | Xlsx
    /// <summary>Rows of a data sink (plugins/input/input-module): no SQL, no connector.</summary>
    | Sink

/// <summary>Origin of a flow source (data/transform/db-transforms-full-coverage, db-coverage.join-union-are-source-constructors): leaf storage constructors
/// (legacy <c>from view/sql/xlsx</c> blocks transpile into Leaf on read) or
/// source composition (<c>InnerJoin(a, b)</c>, <c>UnionAll(a, b)</c> …).
/// Composite references are data inside the source definition — not FlowLink
/// edges, not graph nodes (data/transform/db-transforms-full-coverage, db-coverage.path-stays-linear).</summary>
type JoinCondition =
    { On: string list
      LeftKey: string list
      RightKey: string list }

type SourceOrigin =
    | Leaf of kind: SourceFromKind * value: string * sheet: string option
    | InnerJoin of left: string * right: string * cond: JoinCondition
    | LeftJoin of left: string * right: string * cond: JoinCondition
    | RightJoin of left: string * right: string * cond: JoinCondition
    | FullJoin of left: string * right: string * cond: JoinCondition
    | UnionAll of left: string * right: string

type SourceFrom =
    { Kind: SourceFromKind
      Value: string
      Sheet: string option }

/// <summary>Manifest data plugin selection on a <c>source</c> node.</summary>
type DataFlowProviderBinding =
    /// Same as legacy card <c>datasource</c> — runtime <c>default_provider_id</c>.
    | Infer
    | Named of id: string

type DataFlowSourceDef =
    { Id: string
      Provider: DataFlowProviderBinding
      /// <summary>Where the source comes from (data/transform/db-transforms-full-coverage, db-coverage.join-union-are-source-constructors): a leaf storage
      /// constructor or a composition of two other sources.</summary>
      Origin: SourceOrigin
      /// <summary>Хранение времени в источнике: "utc" | "local". Пусто — не заявлено (по умолчанию UTC).</summary>
      TimeZone: string
      OutputPort: string
      OutputRowType: string
      DefaultOutputPort: string option }

type FlowLinkDef =
    { FromNode: string
      FromPort: string option
      ToNode: string
      ToPort: string option }

type DataFlowInputDecl =
    { Name: string
      PortType: DashPortType option }

type DataFlowTransformParam =
    { Key: string
      Value: string }

type DataFlowTransformStepDef =
    { PluginId: string
      Parameters: DataFlowTransformParam[] }

/// <summary>Typed widget-value port of a filter transformer (presentation/filter/filters-as-flow-nodes):
/// <c>param event_type: string = all</c>. <c>DependsOn</c> carries the
/// cascade-domain edge (<c>depends</c> column of the filters table): the
/// option domain of this parameter is constrained by that parameter's value.
/// <c>ColumnBinding</c> (data/views/managed-views, managed-views.filter-before-aggregation-needs-itvf) is the pushed-down predicate column —
/// the binding the placement resolver carries on the edge; iTVF emission
/// turns it into <c>WHERE col @param</c>.</summary>
type DataFlowParamPortDef =
    { Name: string
      ValueType: string
      Default: string option
      DependsOn: string option
      ColumnBinding: string option }

type DataFlowTransformerDef =
    { Id: string
      Inputs: DataFlowInputDecl[]
      Outputs: (string * string)[]
      Params: DataFlowParamPortDef[]
      DefaultInputPort: string option
      DefaultOutputPort: string option
      Steps: DataFlowTransformStepDef[] }

/// <summary>Parent port name wired to an inner node port on a nested <c>flow</c>.</summary>
type DataFlowCompositePortWire =
    { ExternalName: string
      InnerNodeId: string
      InnerPortName: string }

/// <summary>Named nested <c>flow &lt;id&gt;</c> — same body rules as <c>@flow</c> (data/dataflow/flow-composition-subprocess).</summary>
type DataFlowNestedFlowDef =
    { Id: string
      ExternalInputs: DataFlowCompositePortWire[]
      ExternalOutputs: DataFlowCompositePortWire[]
      Sources: DataFlowSourceDef[]
      Transformers: DataFlowTransformerDef[]
      Links: FlowLinkDef[]
      NestedFlows: DataFlowNestedFlowDef[]
      InnerGraph: FlowGraph
      Diagnostics: FlowGraphDiagnostic[] }

type DataFlowModule =
    { FlowId: string
      Sources: DataFlowSourceDef[]
      Transformers: DataFlowTransformerDef[]
      NestedFlows: DataFlowNestedFlowDef[]
      Links: FlowLinkDef[]
      Graph: FlowGraph
      /// data/transform/port-type-inference: row types synthesized by port type inference (projection
      /// steps). Merge into the document's type catalog alongside declared types.
      InferredRowTypes: RowTypeDef[]
      /// data/views/managed-views: the `module flow <id> view` marker — the explicit opt-in for
      /// emitting the module's chains as managed views (dsc build views).
      EmitViews: bool
      Diagnostics: FlowGraphDiagnostic[] }

    member this.WithSources(sources: DataFlowSourceDef[]) =
        { this with Sources = sources }

    member this.WithTransformers(transformers: DataFlowTransformerDef[]) =
        { this with Transformers = transformers }

    member this.WithLinks(links: FlowLinkDef[]) =
        { this with Links = links }
