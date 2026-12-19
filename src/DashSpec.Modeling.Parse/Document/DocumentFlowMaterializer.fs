namespace DashSpec.Modeling.Parse.Document

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse.Card
open DashSpec.Modeling.Parse.DataFlow
open DashSpec.Modeling.Parse.DataSource

/// <summary>Compile card flow inputs to concrete datasources during Modeling (compiler/modeling-execution/split-fsharp, data/dataflow/data-plane).</summary>
module DocumentFlowMaterializer =

    let private isFlowPlaceholder (source: DataSourceDefinition) =
        source.Kind = DataSourceKind.View
        && String.IsNullOrWhiteSpace source.Value
        && not source.ProviderInfer
        && Option.forall String.IsNullOrWhiteSpace source.ProviderId

    let private portRowType (flow: DataFlowModule) (nodeId: FlowNodeId) (portName: PortName) =
        let source =
            flow.Sources
            |> Seq.tryFind (fun s -> FlowNodeId.create s.Id = nodeId)

        match source with
        | Some s when PortName.create s.OutputPort = portName -> Some s.OutputRowType
        | Some _ -> None
        | None ->
            flow.Transformers
            |> Seq.tryFind (fun t -> FlowNodeId.create t.Id = nodeId)
            |> Option.bind (fun t ->
                t.Outputs
                |> Seq.tryFind (fun (name, _) -> PortName.create name = portName)
                |> Option.map (fun (_, rowType) -> rowType))

    let private toDataSource (flow: DataFlowModule) (source: DataFlowSourceDef) (rowsType: string) =
        let providerInfer = DataFlowProviderBridge.isInfer source.Provider
        let providerId = DataFlowProviderBridge.tryNamedId source.Provider

        match source.Origin with
        | SourceOrigin.Leaf(SourceFromKind.View, value, _) ->
            { Kind = DataSourceKind.View
              Value = value
              SqlCarrier = None
              Sheet = None
              RowsType = rowsType
              TimeZone = source.TimeZone
              ProviderInfer = providerInfer
              ProviderId = providerId }
        | SourceOrigin.Leaf(SourceFromKind.SqlQuery, value, _) ->
            { Kind = DataSourceKind.Sql
              Value = value
              SqlCarrier = Some DataSourceSqlCarrier.Query
              Sheet = None
              RowsType = rowsType
              TimeZone = source.TimeZone
              ProviderInfer = providerInfer
              ProviderId = providerId }
        | SourceOrigin.Leaf(SourceFromKind.SqlFile, value, _) ->
            { Kind = DataSourceKind.Sql
              Value = value
              SqlCarrier = Some DataSourceSqlCarrier.File
              Sheet = None
              RowsType = rowsType
              TimeZone = source.TimeZone
              ProviderInfer = providerInfer
              ProviderId = providerId }
        | SourceOrigin.Leaf(SourceFromKind.Sink, value, _) ->
            { Kind = DataSourceKind.Sink
              Value = value
              SqlCarrier = None
              Sheet = None
              RowsType = rowsType
              TimeZone = source.TimeZone
              ProviderInfer = providerInfer
              ProviderId = providerId }
        | SourceOrigin.Leaf(SourceFromKind.Xlsx, value, sheet) ->
            { Kind = DataSourceKind.Xlsx
              Value = value
              SqlCarrier = None
              Sheet = sheet
              RowsType = rowsType
              TimeZone = source.TimeZone
              ProviderInfer = providerInfer
              ProviderId = providerId }
        | _ ->
            // data/transform/db-transforms-full-coverage, db-coverage.composite-sql-from: a composite source materializes as a Sql/Query
            // datasource whose body is a SELECT over the composed FROM — the same
            // CompositeSql the managed-view emitter rides (SSOT in Parse).
            match CompositeSql.selectBody flow source with
            | Some body ->
                { Kind = DataSourceKind.Sql
                  Value = body
                  SqlCarrier = Some DataSourceSqlCarrier.Query
                  Sheet = None
                  RowsType = rowsType
                  TimeZone = source.TimeZone
                  ProviderInfer = providerInfer
                  ProviderId = providerId }
            | None ->
                raise (
                    DashSpecFlowException(
                        $"flow source '{source.Id}' has a composite origin with no SQL material — sql-file/xlsx sides cannot compose server-side."))

    let private toInputRef (input: CardFlowInput) : DataFlowPathResolver.CardInputRef =
        { Alias = input.Alias
          NodeId = input.NodeId
          PortName = input.PortName }

    let materializeDataSource (flow: DataFlowModule) (input: CardFlowInput) =
        let path = DataFlowPathResolver.resolve flow (toInputRef input)
        let rowType =
            portRowType flow input.NodeId input.PortName
            |> Option.defaultValue path.Source.OutputRowType
        toDataSource flow path.Source rowType

    /// <summary>data/views/managed-views reader path: a card on a view-marked chain reads the physical
    /// managed view by its deterministic name — computed from the parsed module itself
    /// (the <c>ManagedViews</c> SSOT; no on-disk manifest). The card's SQL becomes
    /// <c>SELECT … FROM dashspec_…</c> with card filters as the outer WHERE (predicate
    /// pushdown), the collapsed GROUP BY living in the database. The chain's terminal
    /// row type — inferred or the author's structural twin — rides the same entry, so
    /// the card's RowsType can never go stale against a cached artifact. Not a chain
    /// terminal, or the chain is an iTVF → the graph path, as before.</summary>
    let private materializeManaged
        (catalog: TypeCatalog)
        (flow: DataFlowModule)
        (input: CardFlowInput)
        =
        if not flow.EmitViews then
            None
        else
            let entries = ManagedViews.emit flow catalog

            match ManagedViews.tryFind entries flow.FlowId (FlowNodeId.value input.NodeId) with
            | Some entry when not entry.IsFunction ->
                let rowType =
                    match entry.RowType with
                    | Some rt when not (String.IsNullOrWhiteSpace rt) -> rt
                    | _ -> (DataFlowPathResolver.resolve flow (toInputRef input)).Source.OutputRowType

                Some
                    { Kind = DataSourceKind.View
                      Value = entry.ViewName
                      SqlCarrier = None
                      Sheet = None
                      RowsType = rowType
                      TimeZone = ""
                      ProviderInfer = true
                      ProviderId = None }
            | _ -> None

    let private materializeSlot (catalog: TypeCatalog) (flow: DataFlowModule) (slot: CardDiagramSlot) =
        match slot.FlowInput with
        | None -> slot
        | Some input when not (isFlowPlaceholder slot.DataSource) -> slot
        | Some input ->
            let dataSource =
                match materializeManaged catalog flow input with
                | Some managed -> managed
                | None -> materializeDataSource flow input
            slot |> fun s -> { s with DataSource = dataSource }

    let private materializeCard (catalog: TypeCatalog) (flow: DataFlowModule) (card: CardDefinition) =
        let slots =
            if card.DiagramSlots.Count = 0 then
                card.DiagramSlots
            else
                let built = Dictionary<string, CardDiagramSlot>(StringComparer.OrdinalIgnoreCase)
                for kv in card.DiagramSlots do
                    built.[kv.Key] <- materializeSlot catalog flow kv.Value
                built :> IReadOnlyDictionary<_, _>

        let card' =
            match card.FlowInput with
            | None -> card
            | Some input when not (isFlowPlaceholder card.DataSource) -> card
            | Some input ->
                let dataSource =
                    match materializeManaged catalog flow input with
                    | Some managed -> managed
                    | None -> materializeDataSource flow input
                { card with DataSource = dataSource }

        let primaryRef =
            match card.DiagramSlotRef with
            | Some ref when not (String.IsNullOrWhiteSpace ref) -> Some ref
            | _ -> card.DiagramSlots.Keys |> Seq.tryHead

        let card'' =
            match primaryRef with
            | Some ref when isFlowPlaceholder card'.DataSource && slots.ContainsKey ref ->
                let primary = slots.[ref]
                if not (isFlowPlaceholder primary.DataSource) then
                    { card' with DataSource = primary.DataSource }
                else
                    card'
            | _ -> card'

        if slots.Count = 0 then
            card''
        else
            { card'' with DiagramSlots = slots }

    /// <summary>Apply flow-backed datasources for every card when a module dashflow is present.
    /// Managed views (data/views/managed-views) ride the parsed module — cards on view-marked chains
    /// read the physical views by their deterministic names, computed from the same
    /// AST the DDL emitter uses (no on-disk manifest to go stale).</summary>
    let materialize (document: DashboardDocument) =
        match document.DataFlow with
        | None -> document
        | Some flow ->
            // the card's type contract: author + inferred row types through the ONE
            // tolerant merge (TypeCatalog.withInferred) — the document's ResolvedRowTypes
            // already carry this flow's inferred types
            let catalog =
                TypeCatalog.withInferred "document flow" flow.InferredRowTypes (TypeCatalog.ofDefinitions document.ResolvedRowTypes.Values)

            let cards = document.Cards |> Seq.map (materializeCard catalog flow) |> Seq.toList
            { document with Cards = cards }

