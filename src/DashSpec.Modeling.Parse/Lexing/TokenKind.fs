namespace DashSpec.Modeling.Parse.Lexing

/// Indivisible operator atom in surface syntax (language/syntax/inductive-operator-composition).
[<RequireQualifiedAccess>]
type OperatorAtom =
    | At
    | Bang
    | Eq
    | Dot
    | Slash
    | Comma
    | Colon
    | Minus
    | Greater
    | LBrace
    | RBrace
    | LBracket
    | RBracket
    | LParen
    | RParen

/// Inductive operator algebra (language/syntax/inductive-operator-composition):
/// composite operators (`->` = `-` + `>`, `-->` = `-` + (`-` + `>`), `..` = `.` + `.`, `[]` = `[` + `]`)
/// and circumfix delimiters (`[ … ]`, `( … )`, `{ … }`) are algebraic compositions of <see cref="OperatorAtom"/>.
[<RequireQualifiedAccess>]
type Operator =
    | Atom of OperatorAtom
    | Composite of left: Operator * right: Operator
    | Circumfix of openOp: Operator * closeOp: Operator

type TokenKind =
    | At
    | Bang
    | LBrace
    | RBrace
    | Eq
    | DotDot
    | Dot
    | Slash
    | RelativeDay
    /// <summary>Fixed UTC civil offset literal (<c>UTC</c>, <c>UTC+3</c>, <c>UTC+03:30</c>) for dashflow <c>to_zone</c>.</summary>
    | TimeShift
    /// <summary>IANA tz id (<c>Europe/Moscow</c>, <c>America/New_York</c>, …) — converted to TimeShift at resolve.</summary>
    | IanaZone
    | Comma
    | Colon
    | TableRow
    | FlowArrow
    | LBracket
    | RBracket
    /// <summary>Empty grid cell — <c>[]</c> as a whole token (presentation/layout/assembled-slot-plane, slot-plane.grid-drawn-with-empty-cells).</summary>
    | EmptyCell
    | LParen
    | RParen
    | Ident
    | String
    | HexColor
    | Raw
    | LineComment
    | DocComment
    | BlockComment
    | Newline
    | Eof

module OperatorAtom =

    let tryOfChar (c: char) : OperatorAtom option =
        match c with
        | '@' -> Some OperatorAtom.At
        | '!' -> Some OperatorAtom.Bang
        | '=' -> Some OperatorAtom.Eq
        | '.' -> Some OperatorAtom.Dot
        | '/' -> Some OperatorAtom.Slash
        | ',' -> Some OperatorAtom.Comma
        | ':' -> Some OperatorAtom.Colon
        | '-' -> Some OperatorAtom.Minus
        | '>' -> Some OperatorAtom.Greater
        | '{' -> Some OperatorAtom.LBrace
        | '}' -> Some OperatorAtom.RBrace
        | '[' -> Some OperatorAtom.LBracket
        | ']' -> Some OperatorAtom.RBracket
        | '(' -> Some OperatorAtom.LParen
        | ')' -> Some OperatorAtom.RParen
        | _ -> None

    let format (atom: OperatorAtom) : string =
        match atom with
        | OperatorAtom.At -> "@"
        | OperatorAtom.Bang -> "!"
        | OperatorAtom.Eq -> "="
        | OperatorAtom.Dot -> "."
        | OperatorAtom.Slash -> "/"
        | OperatorAtom.Comma -> ","
        | OperatorAtom.Colon -> ":"
        | OperatorAtom.Minus -> "-"
        | OperatorAtom.Greater -> ">"
        | OperatorAtom.LBrace -> "{"
        | OperatorAtom.RBrace -> "}"
        | OperatorAtom.LBracket -> "["
        | OperatorAtom.RBracket -> "]"
        | OperatorAtom.LParen -> "("
        | OperatorAtom.RParen -> ")"

module Operator =

    let at = Operator.Atom OperatorAtom.At
    let bang = Operator.Atom OperatorAtom.Bang
    let eq = Operator.Atom OperatorAtom.Eq
    let dot = Operator.Atom OperatorAtom.Dot
    let slash = Operator.Atom OperatorAtom.Slash
    let comma = Operator.Atom OperatorAtom.Comma
    let colon = Operator.Atom OperatorAtom.Colon
    let minus = Operator.Atom OperatorAtom.Minus
    let greater = Operator.Atom OperatorAtom.Greater
    let lbrace = Operator.Atom OperatorAtom.LBrace
    let rbrace = Operator.Atom OperatorAtom.RBrace
    let lbracket = Operator.Atom OperatorAtom.LBracket
    let rbracket = Operator.Atom OperatorAtom.RBracket
    let lparen = Operator.Atom OperatorAtom.LParen
    let rparen = Operator.Atom OperatorAtom.RParen

    /// `..` = `.` + `.`
    let dotDot = Operator.Composite(dot, dot)

    /// `->` = `-` + `>`
    let flowArrow = Operator.Composite(minus, greater)

    /// Inductive n-dash flow arrow (`->`, `-->`, `--->`, …).
    let rec flowArrowOfDashCount (dashes: int) : Operator =
        if dashes <= 1 then
            flowArrow
        else
            Operator.Composite(minus, flowArrowOfDashCount (dashes - 1))

    /// `[]` = `[` + `]`
    let emptyCell = Operator.Composite(lbracket, rbracket)

    /// `[ … ]`
    let brackets = Operator.Circumfix(lbracket, rbracket)

    /// `( … )`
    let parens = Operator.Circumfix(lparen, rparen)

    /// `{ … }`
    let braces = Operator.Circumfix(lbrace, rbrace)

    let rec isMinusChain (op: Operator) : bool =
        match op with
        | Operator.Atom OperatorAtom.Minus -> true
        | Operator.Composite(Operator.Atom OperatorAtom.Minus, rest) -> isMinusChain rest
        | _ -> false

    let rec isFlowArrow (op: Operator) : bool =
        match op with
        | Operator.Composite(Operator.Atom OperatorAtom.Minus, Operator.Atom OperatorAtom.Greater) -> true
        | Operator.Composite(Operator.Atom OperatorAtom.Minus, rest) -> isFlowArrow rest
        | _ -> false

    let rec private appendGreaterToMinusChain (op: Operator) : Operator =
        match op with
        | Operator.Atom OperatorAtom.Minus -> Operator.Composite(minus, greater)
        | Operator.Composite(Operator.Atom OperatorAtom.Minus, rest) ->
            Operator.Composite(minus, appendGreaterToMinusChain rest)
        | other -> Operator.Composite(other, greater)

    /// Inductive composition step over adjacent operator atoms (`left + rightAtom -> Operator.Composite`).
    let tryCompose (left: Operator) (rightAtom: OperatorAtom) : Operator option =
        match left, rightAtom with
        | Operator.Atom OperatorAtom.Dot, OperatorAtom.Dot ->
            Some dotDot
        | Operator.Atom OperatorAtom.LBracket, OperatorAtom.RBracket ->
            Some emptyCell
        | op, OperatorAtom.Minus when isMinusChain op ->
            Some(Operator.Composite(minus, op))
        | op, OperatorAtom.Greater when isMinusChain op ->
            Some(appendGreaterToMinusChain op)
        | _ ->
            None

    let tryToTokenKind (op: Operator) : TokenKind option =
        match op with
        | Operator.Atom OperatorAtom.At -> Some TokenKind.At
        | Operator.Atom OperatorAtom.Bang -> Some TokenKind.Bang
        | Operator.Atom OperatorAtom.LBrace -> Some TokenKind.LBrace
        | Operator.Atom OperatorAtom.RBrace -> Some TokenKind.RBrace
        | Operator.Atom OperatorAtom.Eq -> Some TokenKind.Eq
        | Operator.Atom OperatorAtom.Dot -> Some TokenKind.Dot
        | Operator.Atom OperatorAtom.Slash -> Some TokenKind.Slash
        | Operator.Atom OperatorAtom.Comma -> Some TokenKind.Comma
        | Operator.Atom OperatorAtom.Colon -> Some TokenKind.Colon
        | Operator.Atom OperatorAtom.LBracket -> Some TokenKind.LBracket
        | Operator.Atom OperatorAtom.RBracket -> Some TokenKind.RBracket
        | Operator.Atom OperatorAtom.LParen -> Some TokenKind.LParen
        | Operator.Atom OperatorAtom.RParen -> Some TokenKind.RParen
        | Operator.Composite(Operator.Atom OperatorAtom.Dot, Operator.Atom OperatorAtom.Dot) ->
            Some TokenKind.DotDot
        | Operator.Composite(Operator.Atom OperatorAtom.LBracket, Operator.Atom OperatorAtom.RBracket) ->
            Some TokenKind.EmptyCell
        | op when isFlowArrow op ->
            Some TokenKind.FlowArrow
        | _ ->
            None

    let rec format (op: Operator) : string =
        match op with
        | Operator.Atom atom -> OperatorAtom.format atom
        | Operator.Composite(l, r) -> format l + format r
        | Operator.Circumfix(o, c) -> format o + format c

    let tryOfToken (kind: TokenKind) (rawText: string) : Operator option =
        match kind with
        | TokenKind.At -> Some at
        | TokenKind.Bang -> Some bang
        | TokenKind.LBrace -> Some lbrace
        | TokenKind.RBrace -> Some rbrace
        | TokenKind.Eq -> Some eq
        | TokenKind.DotDot -> Some dotDot
        | TokenKind.Dot -> Some dot
        | TokenKind.Slash -> Some slash
        | TokenKind.Comma -> Some comma
        | TokenKind.Colon -> Some colon
        | TokenKind.FlowArrow ->
            let dashCount =
                if isNull rawText || rawText.Length <= 2 then 1
                else rawText.Length - 1
            Some(flowArrowOfDashCount dashCount)
        | TokenKind.LBracket -> Some lbracket
        | TokenKind.RBracket -> Some rbracket
        | TokenKind.EmptyCell -> Some emptyCell
        | TokenKind.LParen -> Some lparen
        | TokenKind.RParen -> Some rparen
        | _ -> None
