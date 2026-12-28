namespace DashSpec.Modeling.Parse.Card

open System
open System.Collections.Generic
open DashSpec.Modeling.Core
open DashSpec.Modeling.Parse
open DashSpec.Modeling.Parse.Lexing
open DashSpec.Modeling.Parse.Phrase
open DashSpec.Modeling.Parse.Syntax

module CardClickParser =

    let internal parseDrillTarget (cardId: string) (raw: string) : DrillTarget =
        let path = DotSyntax.parse raw
        let segments = path.Segments
        let nonEmpty (value: string) = not (String.IsNullOrWhiteSpace value)
        let isCardHead (value: string) = String.Equals(value, "card", StringComparison.OrdinalIgnoreCase)

        // `<slot>` and `<slot>.<payload>` name a slot of the clicked card;
        // `card.<card>.<slot>` and `card.<card>.<slot>.<payload>` name a slot of another card
        // (presentation/card-interior/switch-slot-payloads, a drill into another card).
        match segments with
        | [| head; card; slot |] when isCardHead head && nonEmpty card && nonEmpty slot ->
            { Path = path; SlotId = slot; PayloadId = None; CardId = Some card }
        | [| head; card; slot; payload |] when isCardHead head && nonEmpty card && nonEmpty slot && nonEmpty payload ->
            { Path = path; SlotId = slot; PayloadId = Some payload; CardId = Some card }
        | [| slot |] when nonEmpty slot ->
            { Path = path
              SlotId = slot
              PayloadId = None
              CardId = None }
        | [| slot; payload |] when nonEmpty slot && nonEmpty payload ->
            { Path = path
              SlotId = slot
              PayloadId = Some payload
              CardId = None }
        | _ ->
            raise (
                DashSpecInvalidValueException(
                    DashSpecRules.formatMessage("rule.InvalidValueLiteral.drill_target", cardId, raw),
                    propertyName = "drill"))

    let private validateKnownHandler (cardId: string) (handlerId: string) (parseOptions: DashSpecParseOptions) =
        if parseOptions.KnownActionHandlers.Count = 0 && parseOptions.KnownInteractionHandlers.Count = 0 then ()
        elif parseOptions.KnownActionHandlers.Contains handlerId
             || parseOptions.KnownInteractionHandlers.Contains handlerId then
            ()
        else
            raise (DashSpecParseException($"Card '{cardId}': unknown handler '{handlerId}'."))

    let private parseCallArgs (reader: TokenReader) (cardId: string) =
        let args = Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        if not (reader.IsAt TokenKind.LParen) then args :> IReadOnlyDictionary<_, _>
        else
            reader.Expect TokenKind.LParen
            reader.SkipNewlines()
            while not (reader.IsAt TokenKind.RParen) && not reader.IsEof do
                reader.SkipNewlines()
                if reader.IsAt TokenKind.RParen then ()
                else
                    let name = reader.ReadIdent()
                    if String.IsNullOrWhiteSpace name then
                        raise (DashSpecParseException($"Card '{cardId}': expected argument name in invoke/run call."))
                    reader.Expect TokenKind.Eq
                    args.[name] <- reader.ReadScalarValue()
                    reader.SkipNewlines()
                    if reader.IsAt TokenKind.Comma then reader.Advance()
            reader.Expect TokenKind.RParen
            args :> IReadOnlyDictionary<_, _>

    let private parseInvokeEffect (reader: TokenReader) (cardId: string) (parseOptions: DashSpecParseOptions) =
        let handlerId = reader.ReadIdent()
        if String.IsNullOrWhiteSpace handlerId then
            raise (DashSpecParseException($"Card '{cardId}': invoke requires handler id."))
        validateKnownHandler cardId handlerId parseOptions
        InvokeHandler(handlerId, parseCallArgs reader cardId)

    let private parseShowEffect (reader: TokenReader) (cardId: string) =
        if not (reader.TryKeyword "below") then
            raise (DashSpecParseException($"Card '{cardId}': show supports only 'below' placement in v1."))
        if not (reader.TryKeyword "as") then
            raise (DashSpecParseException($"Card '{cardId}': show below requires 'as list|plain|kv'."))
        let formatToken = reader.ReadIdent()
        if String.IsNullOrWhiteSpace formatToken then
            raise (DashSpecParseException($"Card '{cardId}': show below requires 'as list|plain|kv'."))
        let format =
            match formatToken.ToLowerInvariant() with
            | "list" -> ShowFormat.List
            | "plain" -> ShowFormat.Plain
            | "kv" -> ShowFormat.Kv
            | _ ->
                raise (DashSpecParseException($"Card '{cardId}': show format must be list, plain, or kv; got '{formatToken}'."))
        if not (reader.TryKeyword "from") then
            raise (DashSpecParseException($"Card '{cardId}': show below requires 'from tooltip|cell'."))
        let sourceToken = reader.ReadIdent()
        if String.IsNullOrWhiteSpace sourceToken then
            raise (DashSpecParseException($"Card '{cardId}': show below requires 'from tooltip|cell'."))
        let source =
            match sourceToken.ToLowerInvariant() with
            | "tooltip" -> ShowSource.Tooltip
            | "cell" -> ShowSource.Cell
            | _ ->
                raise (DashSpecParseException($"Card '{cardId}': show source must be tooltip or cell; got '{sourceToken}'."))
        let copyFriendly = reader.TryKeyword "copy"
        let split =
            if reader.TryKeyword "split" then
                if reader.IsAt TokenKind.Eq then reader.Expect TokenKind.Eq
                Some(reader.ReadString())
            else
                None
        ShowSelection(ShowPlacement.Below, format, source, copyFriendly, split)

    let private parseSetBinding (reader: TokenReader) (cardId: string) =
        let filterName = reader.ReadIdent()
        if String.IsNullOrWhiteSpace filterName then
            raise (DashSpecParseException($"Card '{cardId}': set requires filter name."))
        if not (reader.TryKeyword "from") then
            raise (DashSpecParseException($"Card '{cardId}': set {filterName} requires 'from x|y|value'."))
        let field = reader.ReadIdent()
        if String.IsNullOrWhiteSpace field then
            raise (DashSpecParseException($"Card '{cardId}': set {filterName} requires 'from x|y|value'."))
        if not (field.Equals("x", StringComparison.OrdinalIgnoreCase)
                || field.Equals("y", StringComparison.OrdinalIgnoreCase)
                || field.Equals("value", StringComparison.OrdinalIgnoreCase)) then
            raise (DashSpecParseException($"Card '{cardId}': set from field must be x, y, or value; got '{field}'."))
        filterName, field.ToLowerInvariant()

    let private parseSetEffect (reader: TokenReader) (cardId: string) =
        let filterName, field = parseSetBinding reader cardId
        SetFilterFromField(filterName, field)

    let private parseDrillTableFromCellEffect (reader: TokenReader) (cardId: string) (surface: ClickSurface option) =
        if not (reader.TryKeyword "table") then
            raise (DashSpecMissingMemberException("table", $"Card '{cardId}': drill requires 'table <slot>'."))

        let rawSlot = AccessorGrammar.readDotted reader
        if String.IsNullOrWhiteSpace rawSlot then
            raise (DashSpecMissingMemberException("slot", $"Card '{cardId}': drill table requires a slot ref."))
        let targetSlot = parseDrillTarget cardId (rawSlot.Trim())

        let binds = ResizeArray<string * string>()
        reader.SkipNewlines()
        while reader.TryKeyword "set" do
            binds.Add(parseSetBinding reader cardId)
            reader.SkipNewlines()
        // A click on an element carries coordinates — the drill is narrowed by them (`set`); the diagram as a whole
        // has none to read (ClickSurface.needsSet). The generic `on click` keeps the rule of an element.
        if binds.Count = 0 && surface |> Option.forall ClickSurface.needsSet then
            raise (DashSpecMissingMemberException("set", $"Card '{cardId}': drill table requires at least one 'set <filter> from x|y|value'."))
        DrillTableFromCell(binds :> IReadOnlyList<_>, targetSlot)

    /// <summary>The known word an element is written as. A port is a dotted identifier, so in a port (<paramref name="portForm"/>)
    /// an element word with a space is written with an underscore (<c>category_item</c>).</summary>
    let private knownElementWord (knownSources: IReadOnlySet<string>) (portForm: bool) (word: string) : string option =
        if knownSources.Count = 0 then
            Some word
        else
            knownSources
            |> Seq.tryFind (fun known ->
                String.Equals(known, word, StringComparison.OrdinalIgnoreCase)
                || (portForm
                    && String.Equals(known.Replace(' ', '_'), word, StringComparison.OrdinalIgnoreCase)))

    /// <summary>The surface a click comes from, by its word: <c>diagram</c> — the diagram as a whole, a word of the
    /// platform; any other word names an element a renderer declares, so it must be known. One place for the word
    /// of <c>on &lt;source&gt; click</c> and for the port of an <c>action flow</c> link.</summary>
    let parseSurface
        (cardId: string)
        (knownSources: IReadOnlySet<string>)
        (portForm: bool)
        (word: string)
        : ClickSurface =
        if String.Equals(word, ClickSurface.diagramWord, StringComparison.OrdinalIgnoreCase) then
            ClickSurface.Diagram
        else
            match knownElementWord knownSources portForm word with
            | Some known -> ClickSurface.element known
            | None ->
                let declaredList = String.Join(", ", knownSources)

                raise (
                    DashSpecUnknownPropertyException(
                        word,
                        DashSpecRules.formatMessage("rule.UnknownPropertyOrColumn.click_source", cardId, word, declaredList))
                )

    // --- Sourced clicks (presentation/card-click/sourced-clicks): the `on click` table form, via Construct (language/construct/multi-form-constructs) ---

    let private validateFieldWord (cardId: string) (raw: string) (field: string) =
        if not (field.Equals("x", StringComparison.OrdinalIgnoreCase)
                || field.Equals("y", StringComparison.OrdinalIgnoreCase)
                || field.Equals("value", StringComparison.OrdinalIgnoreCase)) then
            raise (
                DashSpecInvalidValueException(
                    DashSpecRules.formatMessage("rule.InvalidValueLiteral.click_set_field", cardId, field, raw),
                    propertyName = "set"))

    /// One `set` cell — `filter=x|y|value` pairs: `activity_hour=x, app_name=y`, tokenized via <see cref="DashSpecLexer"/>.
    let private parseSetCellBinds (cardId: string) (raw: string) : ResizeArray<string * string> =
        let binds = ResizeArray<string * string>()
        let tokens =
            DashSpecLexer.tokenize raw
            |> Seq.filter (fun t -> t.Kind <> TokenKind.Newline && t.Kind <> TokenKind.Eof)
            |> Seq.toArray

        let mutable i = 0
        while i < tokens.Length do
            let start = i
            while i < tokens.Length && tokens.[i].Kind <> TokenKind.Comma do
                i <- i + 1
            let group = tokens.[start .. i - 1]
            match group with
            | [| { Kind = TokenKind.Ident; Value = filterName }
                 { Kind = TokenKind.Eq }
                 { Kind = TokenKind.Ident; Value = fieldRaw } |] ->
                let field = fieldRaw.Trim().ToLowerInvariant()
                validateFieldWord cardId raw field
                binds.Add((filterName.Trim(), field))
            | _ ->
                let fragment = group |> Array.map (fun t -> t.Value) |> String.concat ""
                raise (
                    DashSpecInvalidValueException(
                        DashSpecRules.formatMessage("rule.InvalidValueLiteral.click_set_cell", cardId, fragment, raw),
                        propertyName = "set"))
            if i < tokens.Length && tokens.[i].Kind = TokenKind.Comma then
                i <- i + 1

        binds

    /// `on click { | source | drill | set | … }` rows → sourced handlers. One semantics
    /// path with the block form: rows desugar into the same effects `on <source> click`
    /// parses (`drill table <slot>` + its binds; `-`/empty drill = a set-only click).
    let applyClickTableRows
        (cardId: string)
        (knownSources: IReadOnlySet<string>)
        (addHandler: CardClickHandler -> unit)
        (rows: string list)
        =
        let cellsToHandler (m: Map<string, string>) : CardClickHandler =
            let surface =
                match Construct.tryCell m "source" with
                | Some s -> parseSurface cardId knownSources false (s.Trim())
                | None ->
                    raise (
                        DashSpecMissingMemberException(
                            "source",
                            DashSpecRules.formatMessage("rule.MissingRequiredMember.click_source", cardId)))

            let binds =
                match Construct.tryCell m "set" with
                | Some raw -> parseSetCellBinds cardId raw
                | None -> ResizeArray<string * string>()

            let effects = ResizeArray<CardClickEffect>()

            match Construct.tryCell m "drill" with
            | Some slot ->
                let targetSlot = parseDrillTarget cardId (slot.Trim())

                // The diagram as a whole has no coordinates to narrow the drill by — `set` is optional there.
                if binds.Count = 0 && ClickSurface.needsSet surface then
                    raise (
                        DashSpecMissingMemberException(
                            "set",
                            DashSpecRules.formatMessage("rule.MissingRequiredMember.click_drill_set", cardId, ClickSurface.word surface)))

                effects.Add(DrillTableFromCell(binds :> IReadOnlyList<_>, targetSlot))
            | None ->
                for filterName, field in binds do
                    effects.Add(SetFilterFromField(filterName, field))

            { Surface = surface
              Slot = None
              Effects = effects :> IReadOnlyList<_> }

        let declaration : Construct.Declaration<CardClickHandler> =
            { Name = "click"
              Vocabulary = [ "source"; "drill"; "set" ]
              CellsToRow = cellsToHandler
              ConstructRow = addHandler }

        Construct.applyTableRows declaration rows

    let private parsePreserveFilterList (reader: TokenReader) =
        reader.SkipNewlines()
        if reader.IsEof then Array.empty :> IReadOnlyList<_>
        elif
            match reader.TryPeekIdent() with
            | Some next when String.Equals(next, "end", StringComparison.OrdinalIgnoreCase) -> true
            | _ -> false
        then
            Array.empty :> IReadOnlyList<_>
        else
            reader.ReadCommaListInline()

    let private parseGotoEffect (reader: TokenReader) (cardId: string) =
        if reader.TryKeyword "section" then
            let sectionId = reader.ReadIdent()
            if String.IsNullOrWhiteSpace sectionId then
                raise (DashSpecParseException($"Card '{cardId}': goto section requires section id."))
            GotoSection sectionId
        elif reader.TryKeyword "page" then
            let pageId = reader.ReadIdent()
            if String.IsNullOrWhiteSpace pageId then
                raise (DashSpecParseException($"Card '{cardId}': goto page requires page id."))
            GotoPage pageId
        elif reader.TryKeyword "entry" then
            let entryId = reader.ReadIdent()
            if String.IsNullOrWhiteSpace entryId then
                raise (DashSpecParseException($"Card '{cardId}': goto entry requires catalog entry id."))
            let preserve =
                if reader.TryKeyword "preserving" then
                    if not (reader.TryKeyword "filters") then
                        raise (DashSpecParseException($"Card '{cardId}': goto entry preserving requires 'filters' keyword."))
                    Some(parsePreserveFilterList reader)
                else
                    None
            GotoCatalogEntry(entryId, preserve)
        else
            raise (DashSpecParseException($"Card '{cardId}': goto requires section, page, or entry."))

    let private parseFocusEffect (reader: TokenReader) (cardId: string) =
        let phaseId = reader.ReadIdent()
        if String.IsNullOrWhiteSpace phaseId then
            raise (DashSpecParseException($"Card '{cardId}': focus requires phase id."))
        FocusPhase phaseId

    let private tryParsePhraseEffect
        (reader: TokenReader)
        (cardId: string)
        (templates: IReadOnlyList<PhraseTemplateDescriptor>)
        =
        if templates.Count = 0 then None
        else
            let tokens = PhraseLineReader.readLineTokens reader
            if tokens.Count = 0 then None
            else
                match PhraseTemplateMatcher.tryMatchAny tokens templates with
                | Some(handlerId, args) -> Some(InvokeHandler(handlerId, args))
                | None ->
                    raise (DashSpecParseException($"Card '{cardId}': unrecognized phrase in on click block."))

    /// <summary>The block form of a reaction: <c>on &lt;source&gt; click … end click</c>. <paramref name="surface"/> is what
    /// the click comes from; None — the generic <c>on click</c>, which answers any surface.</summary>
    let parseClickBlock (reader: TokenReader) (cardId: string) (parseOptions: DashSpecParseOptions) (surface: ClickSurface option) =
        BlockSyntax.beginBlock reader
        reader.SkipNewlines()
        let effects = ResizeArray<CardClickEffect>()
        let phraseTemplates =
            parseOptions.PhraseTemplates
            |> Seq.filter (fun x -> String.Equals(x.Scope, PhraseScopes.onClick, StringComparison.OrdinalIgnoreCase))
            |> Seq.toArray

        while not (BlockSyntax.isBlockEnd reader "click" None) && not reader.IsEof do
            reader.SkipNewlines()
            if BlockSyntax.isBlockEnd reader "click" None then ()
            elif reader.TryKeyword "show" then
                effects.Add(parseShowEffect reader cardId)
                reader.SkipNewlines()
            elif reader.TryKeyword "set" || reader.TryKeyword "add" then
                effects.Add(parseSetEffect reader cardId)
                reader.SkipNewlines()
            elif reader.TryKeyword "drill" then
                effects.Add(parseDrillTableFromCellEffect reader cardId surface)
                reader.SkipNewlines()
            elif reader.TryKeyword "goto" then
                effects.Add(parseGotoEffect reader cardId)
                reader.SkipNewlines()
            elif reader.TryKeyword "focus" then
                effects.Add(parseFocusEffect reader cardId)
                reader.SkipNewlines()
            elif reader.TryKeyword "invoke" || reader.TryKeyword "run" then
                effects.Add(parseInvokeEffect reader cardId parseOptions)
                reader.SkipNewlines()
            else
                match tryParsePhraseEffect reader cardId phraseTemplates with
                | Some effect ->
                    effects.Add(effect)
                    reader.SkipNewlines()
                | None -> raise (reader.Unexpected())

        BlockSyntax.expectBlockEnd reader "click" None
        if effects.Count = 0 then
            raise (DashSpecParseException($"Card '{cardId}': on click block requires at least one effect."))
        { Effects = effects :> IReadOnlyList<_> }
