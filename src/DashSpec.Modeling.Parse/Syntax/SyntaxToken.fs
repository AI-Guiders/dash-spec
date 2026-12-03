namespace DashSpec.Modeling.Parse.Syntax

open DashSpec.Modeling.Parse.Lexing

type SyntaxToken =
    { Kind: DashSpecSyntaxKind
      LexKind: TokenKind
      Keyword: DashSpecKeyword option
      Text: string
      Value: string
      Span: TextSpan }

    member this.Operator : Operator option =
        Operator.tryOfToken this.LexKind this.Text
