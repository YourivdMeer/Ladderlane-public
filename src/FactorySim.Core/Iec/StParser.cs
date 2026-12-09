namespace FactorySim.Core.Iec;

/// <summary>
/// Plan 55: reads ST into a syntax tree (recursive descent). There are three entries: a whole text
/// (<see cref="ParseUnit"/>), only the declarations (<see cref="ParseDeclarations"/>) and only the statements
/// (<see cref="ParseBody"/>), as an editor with two panes or a <c>.exp</c> file has them. After a mistake the parser
/// skips to the next <c>;</c> or keyword and goes on, so one run shows more than one mistake, and it says a mistake once.
/// What the built-in PLC does not support is not an error here: it becomes an <c>Unsupported…</c> node with its place,
/// and the binder reports it. The tokens the lexer could not read are not reported again. A missing closing token
/// (<c>;</c>, <c>)</c>, <c>THEN</c>, <c>DO</c>, <c>OF</c>) is reported just after the token before it, so it stands on the
/// line where the token has to be typed (plan 73), with its own code and a text that names only that token (plan 75).
/// </summary>
public static class StParser
{
    public static StParseResult<StUnit> ParseUnit(string source, string? pou = null)
    {
        var parser = new Parser(source, pou, IecPart.Body);
        return parser.Finish(parser.Unit());
    }

    public static StParseResult<IReadOnlyList<VariableBlock>> ParseDeclarations(string source, string? pou = null)
    {
        var parser = new Parser(source, pou, IecPart.Declaration);
        return parser.Finish(parser.Declarations());
    }

    public static StParseResult<IReadOnlyList<Statement>> ParseBody(string source, string? pou = null)
    {
        var parser = new Parser(source, pou, IecPart.Body);
        return parser.Finish(parser.Statements());
    }

    /// <summary>
    /// Plan 77: the text of one data type of a project, without a header: <c>STRUCT … END_STRUCT</c>, <c>(Red, Green := 2)</c> or a type name
    /// (an alias), each with an optional start value after <c>:=</c>. The declaration is named after <paramref name="pou"/>. A text that is
    /// wrong is reported and still gives a declaration (of an unsupported type).
    /// </summary>
    public static StParseResult<TypeDeclaration> ParseTypeSpec(string source, string? pou = null)
    {
        var parser = new Parser(source, pou, IecPart.Declaration);
        return parser.Finish(parser.TypeText(pou ?? string.Empty));
    }

    /// <summary>Plan 77: the text of a type name, such as the return type of a function (<c>INT</c>).</summary>
    public static StParseResult<TypeNode> ParseTypeName(string source, string? pou = null)
    {
        var parser = new Parser(source, pou, IecPart.Declaration);
        return parser.Finish(parser.TypeNameText());
    }

    private sealed class SyntaxAbort : Exception
    {
    }

    private sealed class Parser
    {
        private static readonly HashSet<string> SyncKeywords = new()
        {
            "IF", "CASE", "FOR", "WHILE", "REPEAT", "EXIT", "RETURN", "CONTINUE", "ELSE", "ELSIF", "UNTIL",
            "VAR", "VAR_INPUT", "VAR_OUTPUT", "VAR_IN_OUT", "VAR_GLOBAL", "VAR_TEMP", "VAR_EXTERNAL",
            "PROGRAM", "FUNCTION", "FUNCTION_BLOCK", "TYPE",
        };

        private static readonly Dictionary<string, VarKind> VarKinds = new()
        {
            ["VAR"] = VarKind.Local,
            ["VAR_INPUT"] = VarKind.Input,
            ["VAR_OUTPUT"] = VarKind.Output,
            ["VAR_GLOBAL"] = VarKind.Global,
            ["VAR_IN_OUT"] = VarKind.InOut,
            ["VAR_EXTERNAL"] = VarKind.External,
            ["VAR_TEMP"] = VarKind.Temp,
        };

        private static readonly Dictionary<string, int> BinaryLevels = new()
        {
            ["OR"] = 1,
            ["XOR"] = 2,
            ["AND"] = 3,
            ["&"] = 3,
            ["="] = 4,
            ["<>"] = 4,
            ["<"] = 5,
            [">"] = 5,
            ["<="] = 5,
            [">="] = 5,
            ["+"] = 6,
            ["-"] = 6,
            ["*"] = 7,
            ["/"] = 7,
            ["MOD"] = 7,
        };

        private readonly List<Token> _tokens = new();
        private readonly HashSet<int> _afterError = new();
        private readonly List<IecDiagnostic> _diagnostics = new();
        private readonly List<string> _open = new();
        private readonly string? _pouName;
        private int _p;
        private Token? _prev;
        private bool _recovering;

        public Parser(string source, string? pou, IecPart part)
        {
            _pouName = pou;
            LexResult lexed = StLexer.Lex(source, pou, part);
            _diagnostics.AddRange(lexed.Diagnostics);
            bool afterError = false;
            foreach (Token token in lexed.Tokens)
            {
                if (token.Kind == TokenKind.Error)
                {
                    afterError = true;
                    continue;
                }

                if (afterError)
                {
                    _afterError.Add(_tokens.Count);
                    afterError = false;
                }

                _tokens.Add(token);
            }
        }

        public StParseResult<T> Finish<T>(T value)
        {
            var sorted = _diagnostics.OrderBy(d => d.Origin.Line).ThenBy(d => d.Origin.Column).ToList();
            return new StParseResult<T>(value, sorted);
        }

        // ---------------------------------------------------------------- tokens

        private Token Cur => _tokens[_p];

        private Token Peek(int n) => _tokens[Math.Min(_p + n, _tokens.Count - 1)];

        private bool Eof => Cur.Kind == TokenKind.EndOfFile;

        private bool IsSym(string text) => Cur.IsSymbol(text);

        private bool IsKw(string upper) => Cur.IsKeyword(upper);

        private bool IsWord(string upper) => Cur.Kind is TokenKind.Identifier or TokenKind.Keyword && Cur.Upper == upper;

        private Token Next()
        {
            Token token = Cur;
            if (token.Kind != TokenKind.EndOfFile)
            {
                _p++;
                _prev = token;
            }

            return token;
        }

        private static string Found(Token token) => token.Kind == TokenKind.EndOfFile ? "<end>" : token.Text;

        // ---------------------------------------------------------------- messages

        private void Report(string code, Token at, params object?[] args) => ReportAt(code, at, at.Origin, args);

        /// <summary>
        /// Reports a mistake at <paramref name="origin"/>. <paramref name="at"/> is the token the parser stands on: it decides
        /// whether the mistake is a follow-up of a lexer error (then it is not reported), which the place does not.
        /// </summary>
        private void ReportAt(string code, Token at, IecOrigin origin, params object?[] args)
        {
            int index = _tokens.IndexOf(at);
            bool afterError = index >= 0 && _afterError.Contains(index);
            if (_recovering || afterError)
            {
                return;
            }

            _diagnostics.Add(new IecDiagnostic(code, IecSeverity.Error, origin, args));
        }

        /// <summary>
        /// The place where a closing token has to be typed: the first column after the token before <paramref name="found"/>,
        /// one character wide, on that token's line. At the very start of the text, with no token before it, the place of
        /// <paramref name="found"/>.
        /// </summary>
        private IecOrigin AfterPrevious(Token found)
        {
            Token? last = _prev;
            return last is null ? found.Origin : last.Origin with { Column = last.Origin.Column + last.Origin.Length, Length = 1 };
        }

        /// <summary>
        /// A missing closing token (see <see cref="StParser"/>): reports it after the token before it. The message names only the
        /// token that is missing: the token the parser stands on is on a later line, so the text must not mention it (plan 75).
        /// </summary>
        private void ReportMissing(string expected) =>
            ReportAt(IecCodes.ClosingTokenMissing, Cur, AfterPrevious(Cur), expected);

        /// <summary>Like <see cref="Fail"/>, for a missing closing token: stops the statement, the loop around it skips ahead.</summary>
        private Exception FailMissing(string expected)
        {
            ReportMissing(expected);
            _recovering = true;
            return new SyntaxAbort();
        }

        /// <summary>Reports a mistake and stops the statement or declaration; the loop around it skips ahead.</summary>
        private Exception Fail(string code, Token at, params object?[] args)
        {
            Report(code, at, args);
            _recovering = true;
            return new SyntaxAbort();
        }

        private void Synchronize()
        {
            while (!Eof)
            {
                if (IsSym(";"))
                {
                    Next();
                    break;
                }

                if (Cur.Kind == TokenKind.Keyword && (SyncKeywords.Contains(Cur.Upper) || Cur.Upper.StartsWith("END_", StringComparison.Ordinal)))
                {
                    break;
                }

                Next();
            }

            _recovering = false;
        }

        private IecOrigin SpanFrom(Token first)
        {
            Token? last = _prev;
            if (last is null || last.Origin.Line != first.Origin.Line)
            {
                return first.Origin;
            }

            int length = last.Origin.Column + last.Origin.Length - first.Origin.Column;
            return first.Origin with { Length = Math.Max(first.Origin.Length, length) };
        }

        private Token ExpectKw(string upper)
        {
            if (IsKw(upper))
            {
                return Next();
            }

            // THEN, DO and OF end the line of their IF, WHILE, FOR or CASE; TO and UNTIL do not, so those stay on the next token.
            if (upper is "THEN" or "DO" or "OF")
            {
                throw FailMissing(upper);
            }

            throw Fail(IecCodes.Expected, Cur, upper, Found(Cur));
        }

        private Token ExpectSym(string text)
        {
            if (IsSym(text))
            {
                return Next();
            }

            if (text == ")")
            {
                throw FailMissing(text);
            }

            throw Fail(IecCodes.Expected, Cur, text, Found(Cur));
        }

        /// <summary>A missing <c>;</c> is reported but does not stop the statement, so the next one is still read.</summary>
        private void ExpectSemicolon()
        {
            if (IsSym(";"))
            {
                Next();
                return;
            }

            ReportMissing(";");
        }

        /// <summary>Takes the closing keyword of a block, and a <c>;</c> after it; says so, at the opening keyword, when it is not there.</summary>
        private void ExpectEnd(string end, Token opener)
        {
            if (IsKw(end))
            {
                Next();
                if (IsSym(";"))
                {
                    Next();
                }

                return;
            }

            Report(IecCodes.MissingEnd, opener, opener.Upper, opener.Origin.Line, end);
        }

        // ---------------------------------------------------------------- units

        public StUnit Unit()
        {
            Token first = Cur;
            var pous = new List<PouNode>();
            var globals = new List<VariableBlock>();
            while (!Eof)
            {
                int before = _p;
                try
                {
                    if (IsKw("PROGRAM"))
                    {
                        pous.Add(Program());
                    }
                    else if (IsKw("FUNCTION_BLOCK"))
                    {
                        pous.Add(FunctionBlock());
                    }
                    else if (IsKw("FUNCTION"))
                    {
                        pous.Add(Function());
                    }
                    else if (IsKw("TYPE"))
                    {
                        pous.Add(TypeUnit());
                    }
                    else if (Cur.Kind == TokenKind.Identifier && Cur.Upper is "METHOD" or "PROPERTY" or "INTERFACE")
                    {
                        pous.Add(SkipUnit());
                    }
                    else if (IsKw("VAR_GLOBAL"))
                    {
                        globals.Add(VarBlock());
                    }
                    else
                    {
                        pous.Add(ProgramContents(_pouName ?? string.Empty, Cur));
                    }
                }
                catch (SyntaxAbort)
                {
                    Synchronize();
                }

                if (_p == before)
                {
                    Next();
                }
            }

            return new StUnit(first.Origin, pous, globals);
        }

        private Pou Program()
        {
            Token open = Next();
            if (Cur.Kind != TokenKind.Identifier)
            {
                throw Fail(IecCodes.NameExpected, Cur, Found(Cur));
            }

            string name = Next().Text;
            return ProgramContents(name, open);
        }

        private Pou ProgramContents(string name, Token first)
        {
            var blocks = new List<VariableBlock>();
            while (IsVarKeyword(Cur))
            {
                blocks.Add(VarBlock());
            }

            _open.Add("END_PROGRAM");
            List<Statement> body;
            try
            {
                body = StatementList(() => IsKw("PROGRAM") || IsKw("FUNCTION") || IsKw("FUNCTION_BLOCK") || IsKw("TYPE"));
            }
            finally
            {
                _open.RemoveAt(_open.Count - 1);
            }

            if (IsKw("END_PROGRAM"))
            {
                Next();
                if (IsSym(";"))
                {
                    Next();
                }
            }

            return new Pou(first.Origin, name, blocks, body);
        }

        /// <summary>
        /// <c>FUNCTION_BLOCK name</c>, its variable blocks and statements, up to <c>END_FUNCTION_BLOCK</c> (plan 76). Unlike the
        /// program, the block must be closed: it is the closing word that tells where the block ends when a text holds more units.
        /// </summary>
        private FunctionBlockPou FunctionBlock()
        {
            Token open = Next();
            if (Cur.Kind != TokenKind.Identifier)
            {
                throw Fail(IecCodes.NameExpected, Cur, Found(Cur));
            }

            string name = Next().Text;
            var blocks = new List<VariableBlock>();
            while (IsVarKeyword(Cur))
            {
                blocks.Add(VarBlock());
            }

            _open.Add("END_FUNCTION_BLOCK");
            List<Statement> body;
            try
            {
                body = StatementList(() => IsKw("PROGRAM") || IsKw("FUNCTION") || IsKw("FUNCTION_BLOCK") || IsKw("TYPE"));
            }
            finally
            {
                _open.RemoveAt(_open.Count - 1);
            }

            ExpectEnd("END_FUNCTION_BLOCK", open);
            return new FunctionBlockPou(open.Origin, name, blocks, body);
        }

        /// <summary>
        /// <c>FUNCTION name : type</c>, its variable blocks and statements, up to <c>END_FUNCTION</c> (plan 77). A missing <c>:</c> or return type is
        /// reported and the unit is still read, so the program that calls the function does not get follow-up messages.
        /// </summary>
        private FunctionPou Function()
        {
            Token open = Next();
            if (Cur.Kind != TokenKind.Identifier)
            {
                throw Fail(IecCodes.NameExpected, Cur, Found(Cur));
            }

            string name = Next().Text;
            TypeNode returnType;
            if (IsSym(":"))
            {
                Next();
                returnType = TypeOrPlaceholder();
            }
            else
            {
                Report(IecCodes.Expected, Cur, ":", Found(Cur));
                returnType = new UnsupportedType(Cur.Origin, "type");
            }

            var blocks = new List<VariableBlock>();
            while (IsVarKeyword(Cur))
            {
                blocks.Add(VarBlock());
            }

            _open.Add("END_FUNCTION");
            List<Statement> body;
            try
            {
                body = StatementList(() => IsKw("PROGRAM") || IsKw("FUNCTION") || IsKw("FUNCTION_BLOCK") || IsKw("TYPE"));
            }
            finally
            {
                _open.RemoveAt(_open.Count - 1);
            }

            ExpectEnd("END_FUNCTION", open);
            return new FunctionPou(open.Origin, name, returnType, blocks, body);
        }

        /// <summary>A type; a type that is missing is reported and gives a placeholder, so the unit around it is still read.</summary>
        private TypeNode TypeOrPlaceholder()
        {
            Token at = Cur;
            try
            {
                return Type();
            }
            catch (SyntaxAbort)
            {
                _recovering = false;
                return new UnsupportedType(at.Origin, "type");
            }
        }

        /// <summary><c>TYPE … END_TYPE</c> with one or more type declarations (plan 77).</summary>
        private TypePou TypeUnit()
        {
            Token open = Next();
            var declarations = new List<TypeDeclaration>();
            while (!Eof && !IsKw("END_TYPE") && !AtUnitStart())
            {
                int before = _p;
                try
                {
                    declarations.Add(TypeEntry());
                }
                catch (SyntaxAbort)
                {
                    SynchronizeType();
                }

                if (_p == before)
                {
                    Next();
                }
            }

            ExpectEnd("END_TYPE", open);
            return new TypePou(open.Origin, declarations.Count > 0 ? declarations[0].Name : string.Empty, declarations);
        }

        private bool AtUnitStart() => IsKw("PROGRAM") || IsKw("FUNCTION") || IsKw("FUNCTION_BLOCK") || IsKw("TYPE");

        private void SynchronizeType()
        {
            while (!Eof && !IsKw("END_TYPE") && !AtUnitStart())
            {
                if (IsSym(";"))
                {
                    Next();
                    break;
                }

                Next();
            }

            _recovering = false;
        }

        /// <summary><c>name : spec [:= start] ;</c> inside a <c>TYPE</c>. A structure needs no <c>;</c> after its <c>END_STRUCT</c>.</summary>
        private TypeDeclaration TypeEntry()
        {
            Token first = Cur;
            if (first.Kind != TokenKind.Identifier)
            {
                throw Fail(IecCodes.NameExpected, first, Found(first));
            }

            Next();
            ExpectSym(":");
            TypeNode spec = TypeSpec();
            Expression? initial = null;
            if (IsSym(":="))
            {
                Next();
                initial = spec is UnsupportedType ? SkipStartValue() : StartValue();
            }

            if (spec is StructType && !IsSym(";"))
            {
                return new TypeDeclaration(SpanFrom(first), first.Text, spec, initial);
            }

            ExpectSemicolon();
            return new TypeDeclaration(SpanFrom(first), first.Text, spec, initial);
        }

        /// <summary>The text of one data type of a project: a type without its name (see <see cref="StParser.ParseTypeSpec"/>).</summary>
        public TypeDeclaration TypeText(string name)
        {
            Token first = Cur;
            TypeNode spec;
            Expression? initial = null;
            try
            {
                spec = TypeSpec();
                if (IsSym(":="))
                {
                    Next();
                    initial = spec is UnsupportedType ? SkipStartValue() : StartValue();
                }

                if (IsSym(";"))
                {
                    Next();
                }

                if (!Eof)
                {
                    Report(IecCodes.UnexpectedToken, Cur, Found(Cur));
                }
            }
            catch (SyntaxAbort)
            {
                _recovering = false;
                spec = new UnsupportedType(first.Origin, "type");
            }

            return new TypeDeclaration(first.Origin, name, spec, initial);
        }

        /// <summary>The text of a type name, such as a return type (see <see cref="StParser.ParseTypeName"/>).</summary>
        public TypeNode TypeNameText()
        {
            Token first = Cur;
            try
            {
                TypeNode type = Type();
                if (!Eof)
                {
                    Report(IecCodes.UnexpectedToken, Cur, Found(Cur));
                }

                return type;
            }
            catch (SyntaxAbort)
            {
                _recovering = false;
                return new UnsupportedType(first.Origin, "type");
            }
        }

        /// <summary>The type of a <c>TYPE</c>: a structure or an enumeration written out, or the same as in a variable (a name, <c>ARRAY …</c>).</summary>
        private TypeNode TypeSpec()
        {
            if (IsKw("STRUCT"))
            {
                return StructBody();
            }

            if (IsSym("("))
            {
                return EnumBody();
            }

            return Type();
        }

        private StructType StructBody()
        {
            Token open = Next();
            var fields = new List<VariableDeclaration>();
            while (!Eof && !IsKw("END_STRUCT") && !(Cur.Kind == TokenKind.Keyword && Cur.Upper is not ("AT" or "OF")))
            {
                int before = _p;
                try
                {
                    Declaration(fields);
                }
                catch (SyntaxAbort)
                {
                    SynchronizeField();
                }

                if (_p == before)
                {
                    Next();
                }
            }

            if (IsKw("END_STRUCT"))
            {
                Next();
            }
            else
            {
                Report(IecCodes.MissingEnd, open, "STRUCT", open.Origin.Line, "END_STRUCT");
            }

            return new StructType(SpanFrom(open), fields);
        }

        private void SynchronizeField()
        {
            while (!Eof && !IsKw("END_STRUCT") && !(Cur.Kind == TokenKind.Keyword && Cur.Upper is not ("AT" or "OF")))
            {
                if (IsSym(";"))
                {
                    Next();
                    break;
                }

                Next();
            }

            _recovering = false;
        }

        private EnumType EnumBody()
        {
            Token open = Next();
            var members = new List<EnumMemberDeclaration>();
            while (!Eof && !IsSym(")"))
            {
                if (Cur.Kind != TokenKind.Identifier)
                {
                    throw Fail(IecCodes.NameExpected, Cur, Found(Cur));
                }

                Token name = Next();
                Expression? value = null;
                if (IsSym(":="))
                {
                    Next();
                    value = ParseExpression();
                }

                members.Add(new EnumMemberDeclaration(SpanFrom(name), name.Text, value));
                if (IsSym(","))
                {
                    Next();
                    continue;
                }

                break;
            }

            ExpectSym(")");
            return new EnumType(SpanFrom(open), members);
        }

        /// <summary>A start value after <c>:=</c>; a structure start value, <c>(x := 1, y := 2)</c>, is skipped and kept as an unsupported expression.</summary>
        private Expression StartValue()
        {
            if (IsSym("(") && Peek(1).Kind == TokenKind.Identifier && Peek(2).IsSymbol(":="))
            {
                return SkipStartValue("structure start value");
            }

            if (IsSym("["))
            {
                return ArrayStartValue();
            }

            return ParseExpression();
        }

        /// <summary><c>[1, 2, 3]</c> or <c>[3(0), 5]</c> (plan 78): the values of an array, row by row, each with an optional repeat count.</summary>
        private ArrayLiteral ArrayStartValue()
        {
            Token open = Next();
            var items = new List<ArrayItem>();
            while (true)
            {
                Token start = Cur;
                Expression first = ParseExpression();
                if (IsSym("("))
                {
                    Next();
                    Expression value = ParseExpression();
                    ExpectSym(")");
                    items.Add(new ArrayItem(SpanFrom(start), first, value));
                }
                else
                {
                    items.Add(new ArrayItem(SpanFrom(start), null, first));
                }

                if (IsSym(","))
                {
                    Next();
                    continue;
                }

                break;
            }

            ExpectSym("]");
            return new ArrayLiteral(SpanFrom(open), items);
        }

        private UnsupportedExpression SkipStartValue(string construct = "start value")
        {
            Token first = Cur;
            SkipInitializer();
            return new UnsupportedExpression(SpanFrom(first), construct);
        }

        private UnsupportedPou SkipUnit()
        {
            Token open = Next();
            string construct = open.Upper;
            string name = Cur.Kind == TokenKind.Identifier ? Cur.Text : string.Empty;
            string end = "END_" + construct;
            while (!Eof && Cur.Upper != end)
            {
                Next();
            }

            if (!Eof)
            {
                Next();
                if (IsSym(";"))
                {
                    Next();
                }
            }

            return new UnsupportedPou(open.Origin, name, construct);
        }

        public IReadOnlyList<VariableBlock> Declarations()
        {
            var blocks = new List<VariableBlock>();
            if (IsKw("PROGRAM") || IsKw("FUNCTION") || IsKw("FUNCTION_BLOCK"))
            {
                while (!Eof && !IsVarKeyword(Cur))
                {
                    Next();
                }
            }

            while (!Eof)
            {
                int before = _p;
                if (IsVarKeyword(Cur))
                {
                    try
                    {
                        blocks.Add(VarBlock());
                    }
                    catch (SyntaxAbort)
                    {
                        Synchronize();
                    }
                }
                else
                {
                    Report(IecCodes.UnexpectedToken, Cur, Found(Cur));
                    _recovering = false;
                    break;
                }

                if (_p == before)
                {
                    Next();
                }
            }

            return blocks;
        }

        public IReadOnlyList<Statement> Statements() => StatementList(null);

        // ---------------------------------------------------------------- declarations

        private static bool IsVarKeyword(Token token) => token.Kind == TokenKind.Keyword && VarKinds.ContainsKey(token.Upper);

        private VariableBlock VarBlock()
        {
            Token open = Next();
            VarKind kind = VarKinds[open.Upper];
            bool constant = false, retain = false, persistent = false;
            while (Cur.Kind == TokenKind.Keyword && Cur.Upper is "CONSTANT" or "RETAIN" or "PERSISTENT")
            {
                switch (Next().Upper)
                {
                    case "CONSTANT":
                        constant = true;
                        break;
                    case "RETAIN":
                        retain = true;
                        break;
                    default:
                        persistent = true;
                        break;
                }
            }

            var variables = new List<VariableDeclaration>();
            while (!Eof && !IsKw("END_VAR") && !(Cur.Kind == TokenKind.Keyword && Cur.Upper is not ("AT" or "OF")))
            {
                int before = _p;
                try
                {
                    Declaration(variables);
                }
                catch (SyntaxAbort)
                {
                    SynchronizeDeclaration();
                }

                if (_p == before)
                {
                    Next();
                }
            }

            ExpectEndVar(open);
            return new VariableBlock(open.Origin, kind, constant, retain, persistent, variables);
        }

        private void ExpectEndVar(Token open)
        {
            if (IsKw("END_VAR"))
            {
                Next();
                return;
            }

            Report(IecCodes.MissingEnd, open, "VAR", open.Origin.Line, "END_VAR");
        }

        private void SynchronizeDeclaration()
        {
            while (!Eof && !IsKw("END_VAR") && !(Cur.Kind == TokenKind.Keyword && Cur.Upper is not ("AT" or "OF")))
            {
                if (IsSym(";"))
                {
                    Next();
                    break;
                }

                Next();
            }

            _recovering = false;
        }

        private void Declaration(List<VariableDeclaration> into)
        {
            var names = new List<(Token Name, string? Address)>();
            while (true)
            {
                if (Cur.Kind != TokenKind.Identifier)
                {
                    throw Fail(IecCodes.NameExpected, Cur, Found(Cur));
                }

                Token name = Next();
                string? address = null;
                if (IsKw("AT"))
                {
                    Next();
                    if (Cur.Kind != TokenKind.DirectAddress)
                    {
                        throw Fail(IecCodes.Expected, Cur, "%IX0.0", Found(Cur));
                    }

                    address = Next().Text;
                }

                names.Add((name, address));
                if (IsSym(","))
                {
                    Next();
                    continue;
                }

                break;
            }

            ExpectSym(":");
            TypeNode type = Type();
            Expression? initial = null;
            if (IsSym(":="))
            {
                Next();
                if (type is UnsupportedType)
                {
                    SkipInitializer();
                }
                else
                {
                    initial = StartValue();
                }
            }

            foreach ((Token name, string? address) in names)
            {
                into.Add(new VariableDeclaration(SpanFrom(name), name.Text, type, initial, address));
            }

            ExpectSemicolon();
        }

        private TypeNode Type()
        {
            Token first = Cur;
            if (first.IsKeyword("ARRAY"))
            {
                return ArrayTypeBody();
            }

            if (first.IsKeyword("STRUCT"))
            {
                Next();
                int depth = 1;
                while (!Eof && depth > 0)
                {
                    if (IsKw("STRUCT"))
                    {
                        depth++;
                    }
                    else if (IsKw("END_STRUCT"))
                    {
                        depth--;
                    }

                    Next();
                }

                return new UnsupportedType(SpanFrom(first), "STRUCT");
            }

            if (first.IsSymbol("("))
            {
                SkipGroup("(", ")");
                return new UnsupportedType(SpanFrom(first), "enumeration");
            }

            if (first.Kind == TokenKind.Identifier)
            {
                if (first.Upper is "POINTER" or "REFERENCE" && Peek(1).IsKeyword("TO"))
                {
                    SkipTypeTail();
                    return new UnsupportedType(SpanFrom(first), first.Upper + " TO");
                }

                Next();
                string name = first.Text;
                while (IsSym(".") && Peek(1).Kind == TokenKind.Identifier)
                {
                    Next();
                    name += "." + Next().Text;
                }

                if (first.Upper is "STRING" or "WSTRING")
                {
                    if (IsSym("("))
                    {
                        SkipGroup("(", ")");
                    }
                    else if (IsSym("["))
                    {
                        SkipGroup("[", "]");
                    }
                }

                return new NamedType(SpanFrom(first), name);
            }

            throw Fail(IecCodes.TypeExpected, Cur, Found(Cur));
        }

        /// <summary><c>ARRAY [1..5, 0..2] OF INT</c> (plan 78): one to three dimensions; whether the bounds are fixed, the binder decides.</summary>
        private ArrayType ArrayTypeBody()
        {
            Token first = Next();
            ExpectSym("[");
            var dimensions = new List<ArrayDimension>();
            while (true)
            {
                Token start = Cur;
                Expression low = ParseExpression();
                ExpectSym("..");
                Expression high = ParseExpression();
                dimensions.Add(new ArrayDimension(SpanFrom(start), low, high));
                if (IsSym(","))
                {
                    Next();
                    continue;
                }

                break;
            }

            ExpectSym("]");
            ExpectKw("OF");
            TypeNode element = Type();
            return new ArrayType(SpanFrom(first), dimensions, element);
        }

        /// <summary>Skips a group in brackets, keeping count of nested ones; stops at the end of the text or a <c>;</c>.</summary>
        private void SkipGroup(string open, string close)
        {
            int depth = 0;
            while (!Eof)
            {
                if (IsSym(open))
                {
                    depth++;
                }
                else if (IsSym(close))
                {
                    depth--;
                    if (depth <= 0)
                    {
                        Next();
                        return;
                    }
                }
                else if (IsSym(";") || IsKw("END_VAR"))
                {
                    return;
                }

                Next();
            }
        }

        private void SkipTypeTail()
        {
            int depth = 0;
            while (!Eof && !IsKw("END_VAR"))
            {
                if (depth == 0 && (IsSym(";") || IsSym(":=")))
                {
                    return;
                }

                if (IsSym("(") || IsSym("["))
                {
                    depth++;
                }
                else if (IsSym(")") || IsSym("]"))
                {
                    depth = Math.Max(0, depth - 1);
                }

                Next();
            }
        }

        private void SkipInitializer()
        {
            int depth = 0;
            while (!Eof && !IsKw("END_VAR"))
            {
                if (depth == 0 && IsSym(";"))
                {
                    return;
                }

                if (IsSym("(") || IsSym("["))
                {
                    depth++;
                }
                else if (IsSym(")") || IsSym("]"))
                {
                    depth = Math.Max(0, depth - 1);
                }

                Next();
            }
        }

        // ---------------------------------------------------------------- statements

        private bool AtCloser() => Cur.Kind == TokenKind.Keyword && _open.Contains(Cur.Upper);

        private List<Statement> StatementList(Func<bool>? stopHere)
        {
            var list = new List<Statement>();
            while (!Eof && !AtCloser() && !(stopHere?.Invoke() ?? false))
            {
                int before = _p;
                try
                {
                    list.Add(Statement());
                }
                catch (SyntaxAbort)
                {
                    Synchronize();
                }

                if (_p == before)
                {
                    Next();
                }
            }

            return list;
        }

        private List<Statement> Block(Func<bool>? stopHere, params string[] closers)
        {
            _open.AddRange(closers);
            try
            {
                return StatementList(stopHere);
            }
            finally
            {
                _open.RemoveRange(_open.Count - closers.Length, closers.Length);
            }
        }

        private Statement Statement()
        {
            Token first = Cur;
            if (first.IsSymbol(";"))
            {
                Next();
                return new EmptyStatement(first.Origin);
            }

            if (first.Kind == TokenKind.Keyword)
            {
                switch (first.Upper)
                {
                    case "IF":
                        return If();
                    case "CASE":
                        return Case();
                    case "FOR":
                        return For();
                    case "WHILE":
                        return While();
                    case "REPEAT":
                        return Repeat();
                    case "EXIT":
                        Next();
                        ExpectSemicolon();
                        return new ExitStatement(first.Origin);
                    case "RETURN":
                        Next();
                        ExpectSemicolon();
                        return new ReturnStatement(first.Origin);
                    case "CONTINUE":
                        Next();
                        ExpectSemicolon();
                        return new UnsupportedStatement(first.Origin, "CONTINUE");
                }

                throw Fail(IecCodes.UnexpectedToken, first, first.Text);
            }

            if (first.Kind != TokenKind.Identifier)
            {
                throw Fail(IecCodes.UnexpectedToken, first, Found(first));
            }

            Expression target = NameOrCall();
            if (IsSym(":="))
            {
                Next();
                Expression value = ParseExpression();
                IecOrigin origin = SpanFrom(first);
                ExpectSemicolon();
                return new AssignmentStatement(origin, target, value);
            }

            if (target is CallExpression call)
            {
                IecOrigin origin = SpanFrom(first);
                ExpectSemicolon();
                return new CallStatement(origin, call);
            }

            throw Fail(IecCodes.Expected, Cur, ":=", Found(Cur));
        }

        private Statement If()
        {
            Token open = Next();
            var branches = new List<IfBranch>();
            List<Statement>? elseBody = null;
            Token branchStart = open;
            while (true)
            {
                Expression condition = ParseExpression();
                ExpectKw("THEN");
                List<Statement> body = Block(null, "ELSIF", "ELSE", "END_IF");
                branches.Add(new IfBranch(branchStart.Origin, condition, body));
                if (IsKw("ELSIF"))
                {
                    branchStart = Next();
                    continue;
                }

                break;
            }

            if (IsKw("ELSE"))
            {
                Next();
                elseBody = Block(null, "END_IF");
            }

            ExpectEnd("END_IF", open);
            return new IfStatement(SpanFrom(open), branches, elseBody);
        }

        private Statement Case()
        {
            Token open = Next();
            Expression selector = ParseExpression();
            ExpectKw("OF");
            var branches = new List<CaseBranch>();
            List<Statement>? elseBody = null;
            _open.Add("END_CASE");
            _open.Add("ELSE");
            try
            {
                while (!Eof && !IsKw("END_CASE"))
                {
                    int before = _p;
                    try
                    {
                        if (IsKw("ELSE"))
                        {
                            Next();
                            elseBody = StatementList(null);
                            break;
                        }

                        if (!IsLabelStart())
                        {
                            throw Fail(IecCodes.UnexpectedToken, Cur, Found(Cur));
                        }

                        Token labelStart = Cur;
                        var labels = new List<CaseLabel>();
                        while (true)
                        {
                            Token from = Cur;
                            Expression low = ParseExpression();
                            Expression? high = null;
                            if (IsSym(".."))
                            {
                                Next();
                                high = ParseExpression();
                            }

                            labels.Add(new CaseLabel(SpanFrom(from), low, high));
                            if (IsSym(","))
                            {
                                Next();
                                continue;
                            }

                            break;
                        }

                        ExpectSym(":");
                        List<Statement> body = StatementList(IsLabelStart);
                        branches.Add(new CaseBranch(labelStart.Origin, labels, body));
                    }
                    catch (SyntaxAbort)
                    {
                        Synchronize();
                    }

                    if (_p == before)
                    {
                        Next();
                    }
                }
            }
            finally
            {
                _open.RemoveRange(_open.Count - 2, 2);
            }

            ExpectEnd("END_CASE", open);
            return new CaseStatement(SpanFrom(open), selector, branches, elseBody);
        }

        /// <summary>
        /// True when the tokens ahead are the labels of a <c>CASE</c> branch: values, names, <c>-</c>, <c>..</c> and <c>,</c>
        /// followed by a single <c>:</c>. An assignment (<c>:=</c>) or a call is not.
        /// </summary>
        private bool IsLabelStart()
        {
            int i = 0;
            bool any = false;
            while (true)
            {
                Token t = Peek(i);
                bool part = t.Kind is TokenKind.Integer or TokenKind.Identifier or TokenKind.Boolean
                    || (t.Kind == TokenKind.Symbol && t.Text is "-" or ".." or "," or ".");
                if (!part)
                {
                    break;
                }

                any = true;
                i++;
            }

            return any && Peek(i).IsSymbol(":");
        }

        private Statement For()
        {
            Token open = Next();
            Expression counter = NameOrCall();
            if (counter is not NameExpression name)
            {
                throw Fail(IecCodes.NameExpected, open, Found(open));
            }

            ExpectSym(":=");
            Expression from = ParseExpression();
            ExpectKw("TO");
            Expression to = ParseExpression();
            Expression? step = null;
            if (IsKw("BY"))
            {
                Next();
                step = ParseExpression();
            }

            ExpectKw("DO");
            List<Statement> body = Block(null, "END_FOR");
            ExpectEnd("END_FOR", open);
            return new ForStatement(SpanFrom(open), name, from, to, step, body);
        }

        private Statement While()
        {
            Token open = Next();
            Expression condition = ParseExpression();
            ExpectKw("DO");
            List<Statement> body = Block(null, "END_WHILE");
            ExpectEnd("END_WHILE", open);
            return new WhileStatement(SpanFrom(open), condition, body);
        }

        private Statement Repeat()
        {
            Token open = Next();
            List<Statement> body = Block(null, "UNTIL", "END_REPEAT");
            ExpectKw("UNTIL");
            Expression until = ParseExpression();
            ExpectEnd("END_REPEAT", open);
            return new RepeatStatement(SpanFrom(open), body, until);
        }

        // ---------------------------------------------------------------- expressions

        private Expression ParseExpression() => Binary(1);

        private Expression Binary(int minimum)
        {
            Token first = Cur;
            Expression left = Unary();
            while (true)
            {
                string? op = BinaryOperator(Cur);
                if (op is null || BinaryLevels[op] < minimum)
                {
                    return left;
                }

                int level = BinaryLevels[op];
                Next();
                Expression right = Binary(level + 1);
                left = new BinaryExpression(SpanFrom(first), op, left, right);
            }
        }

        private static string? BinaryOperator(Token token)
        {
            if (token.Kind == TokenKind.Symbol && BinaryLevels.ContainsKey(token.Text))
            {
                return token.Text == "&" ? "AND" : token.Text;
            }

            if (token.Kind == TokenKind.Keyword && token.Upper is "OR" or "XOR" or "AND" or "MOD")
            {
                return token.Upper;
            }

            return null;
        }

        private bool AtUnaryOperator() => IsSym("-") || IsSym("+") || IsKw("NOT");

        private Expression Unary()
        {
            Token first = Cur;
            if (AtUnaryOperator())
            {
                Next();
                Expression operand = Unary();
                return new UnaryExpression(SpanFrom(first), first.Kind == TokenKind.Keyword ? "NOT" : first.Text, operand);
            }

            return Power();
        }

        private Expression Power()
        {
            Token first = Cur;
            Expression left = Primary();
            while (IsSym("**"))
            {
                Next();
                Expression right = AtUnaryOperator() ? Unary() : Primary();
                left = new BinaryExpression(SpanFrom(first), "**", left, right);
            }

            return left;
        }

        private Expression Primary()
        {
            Token t = Cur;
            switch (t.Kind)
            {
                case TokenKind.Integer:
                case TokenKind.Real:
                case TokenKind.Boolean:
                case TokenKind.Time:
                case TokenKind.String:
                    Next();
                    return new LiteralExpression(t.Origin, t);
                case TokenKind.DirectAddress:
                    Next();
                    return new UnsupportedExpression(t.Origin, "direct address");
                case TokenKind.Identifier:
                    return NameOrCall();
                case TokenKind.Symbol when t.Text == "(":
                    Next();
                    Expression inner = ParseExpression();
                    ExpectSym(")");
                    return inner;
            }

            throw Fail(IecCodes.ExpressionExpected, t, Found(t));
        }

        /// <summary>
        /// A name, a call, or a name with an index or a bit (plan 78: <c>a[i].x</c>, <c>w.3</c>). A pointer (<c>^</c>) is not supported and gives an unsupported
        /// expression. A dotted name without index or bit stays one <see cref="NameExpression"/>.
        /// </summary>
        private Expression NameOrCall()
        {
            Token first = Cur;
            if (first.Kind != TokenKind.Identifier)
            {
                throw Fail(IecCodes.NameExpected, first, Found(first));
            }

            Next();
            var parts = new List<string> { first.Text };
            var segments = new List<NameSegment>();
            var segmentFirst = first;
            IReadOnlyList<Expression>? indices = null;
            int? bit = null;
            bool access = false;
            bool bitDone = false;
            bool pointer = false;
            while (true)
            {
                if (IsSym("["))
                {
                    if (indices is not null)
                    {
                        throw Fail(IecCodes.UnexpectedToken, Cur, Cur.Text);
                    }

                    Next();
                    var list = new List<Expression>();
                    while (true)
                    {
                        list.Add(ParseExpression());
                        if (IsSym(","))
                        {
                            Next();
                            continue;
                        }

                        break;
                    }

                    ExpectSym("]");
                    indices = list;
                    access = true;
                    continue;
                }

                if (IsSym("."))
                {
                    IecOrigin segmentOrigin = SpanFrom(segmentFirst);
                    Next();
                    if (Cur.Kind == TokenKind.Identifier)
                    {
                        segments.Add(new NameSegment(segmentOrigin, parts[^1], indices));
                        indices = null;
                        segmentFirst = Cur;
                        parts.Add(Next().Text);
                        continue;
                    }

                    if (Cur.Kind == TokenKind.Integer && Cur.Base == 10)
                    {
                        Token number = Next();
                        bit = number.IntegerValue > 4096 ? 4096 : (int)number.IntegerValue;
                        segments.Add(new NameSegment(segmentOrigin, parts[^1], indices));
                        access = true;
                        bitDone = true;
                        break;
                    }

                    throw Fail(IecCodes.NameExpected, Cur, Found(Cur));
                }

                if (IsSym("^"))
                {
                    Next();
                    pointer = true;
                    continue;
                }

                break;
            }

            if (pointer)
            {
                return new UnsupportedExpression(SpanFrom(first), "^");
            }

            if (access)
            {
                if (!bitDone)
                {
                    segments.Add(new NameSegment(SpanFrom(segmentFirst), parts[^1], indices));
                }

                return new AccessExpression(SpanFrom(first), segments, bit);
            }

            var name = new NameExpression(SpanFrom(first), parts);
            if (!IsSym("("))
            {
                return name;
            }

            Next();
            var arguments = new List<CallArgument>();
            if (!IsSym(")"))
            {
                while (true)
                {
                    Token argumentStart = Cur;
                    string? argumentName = null;
                    bool output = false;
                    if (Cur.Kind == TokenKind.Identifier && (Peek(1).IsSymbol(":=") || Peek(1).IsSymbol("=>")))
                    {
                        argumentName = Next().Text;
                        output = Next().Text == "=>";
                    }

                    Expression value = ParseExpression();
                    arguments.Add(new CallArgument(SpanFrom(argumentStart), argumentName, output, value));
                    if (IsSym(","))
                    {
                        Next();
                        continue;
                    }

                    break;
                }
            }

            ExpectSym(")");
            return new CallExpression(SpanFrom(first), name, arguments);
        }
    }
}
