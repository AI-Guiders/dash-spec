namespace DashSpec.Modeling.Parse.Lexing

[<Struct>]
type Token =
    { Kind: TokenKind
      Value: string
      Start: int
      Length: int }

    member this.Operator : Operator option =
        Operator.tryOfToken this.Kind this.Value

type ColumnBindingValue = { Column: string; Alias: string option }
