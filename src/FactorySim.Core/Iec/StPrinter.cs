using System.Text;

namespace FactorySim.Core.Iec;

/// <summary>
/// Plan 55: writes a syntax tree as tidy ST ("normalised ST"): keywords in capitals, four spaces per level, one statement
/// per line, and parentheses only where the order of operations needs them. Comments and pragmas are not in the tree, so
/// they are not in the output. Whatever the built-in PLC does not support is written as a comment
/// <c>(* not supported: … *)</c>; the rest of the output reads again to the same tree.
/// </summary>
public static class StPrinter
{
    private const string Indent = "    ";

    private static readonly Dictionary<string, int> Levels = new()
    {
        ["OR"] = 1,
        ["XOR"] = 2,
        ["AND"] = 3,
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
        ["**"] = 9,
    };

    private const int UnaryLevel = 8;

    private const int AtomLevel = 10;

    public static string Print(StUnit unit)
    {
        var sb = new StringBuilder();
        var parts = new List<string>();
        foreach (VariableBlock block in unit.GlobalBlocks)
        {
            var part = new StringBuilder();
            Block(part, block);
            parts.Add(part.ToString());
        }

        foreach (PouNode pou in unit.Pous)
        {
            var part = new StringBuilder();
            switch (pou)
            {
                case Pou program:
                    Program(part, program);
                    break;
                case FunctionBlockPou block:
                    FunctionBlock(part, block);
                    break;
                case FunctionPou function:
                    Function(part, function);
                    break;
                case TypePou types:
                    Types(part, types);
                    break;
                case UnsupportedPou unsupported:
                    part.Append("(* not supported: ").Append(unsupported.Construct);
                    if (unsupported.Name.Length > 0)
                    {
                        part.Append(' ').Append(unsupported.Name);
                    }

                    part.Append(" *)\n");
                    break;
            }

            parts.Add(part.ToString());
        }

        sb.Append(string.Join("\n", parts));
        return sb.ToString();
    }

    public static string Print(IReadOnlyList<Statement> body)
    {
        var sb = new StringBuilder();
        Statements(sb, body, 0);
        return sb.ToString();
    }

    public static string Print(IReadOnlyList<VariableBlock> blocks)
    {
        var sb = new StringBuilder();
        foreach (VariableBlock block in blocks)
        {
            Block(sb, block);
        }

        return sb.ToString();
    }

    public static string Print(Expression expression) => Expr(expression);

    // ---------------------------------------------------------------- declarations

    private static void Program(StringBuilder sb, Pou program)
    {
        if (program.Name.Length > 0)
        {
            sb.Append("PROGRAM ").Append(program.Name).Append('\n');
        }

        foreach (VariableBlock block in program.Blocks)
        {
            Block(sb, block);
        }

        if (program.Blocks.Count > 0 && program.Body.Count > 0)
        {
            sb.Append('\n');
        }

        Statements(sb, program.Body, 0);
        if (program.Name.Length > 0)
        {
            sb.Append("END_PROGRAM\n");
        }
    }

    private static void FunctionBlock(StringBuilder sb, FunctionBlockPou block)
    {
        sb.Append("FUNCTION_BLOCK ").Append(block.Name).Append('\n');
        foreach (VariableBlock variables in block.Blocks)
        {
            Block(sb, variables);
        }

        if (block.Blocks.Count > 0 && block.Body.Count > 0)
        {
            sb.Append('\n');
        }

        Statements(sb, block.Body, 0);
        sb.Append("END_FUNCTION_BLOCK\n");
    }

    private static void Function(StringBuilder sb, FunctionPou function)
    {
        sb.Append("FUNCTION ").Append(function.Name).Append(" : ").Append(TypeText(function.ReturnType)).Append('\n');
        foreach (VariableBlock variables in function.Blocks)
        {
            Block(sb, variables);
        }

        if (function.Blocks.Count > 0 && function.Body.Count > 0)
        {
            sb.Append('\n');
        }

        Statements(sb, function.Body, 0);
        sb.Append("END_FUNCTION\n");
    }

    private static void Types(StringBuilder sb, TypePou types)
    {
        sb.Append("TYPE\n");
        foreach (TypeDeclaration declaration in types.Declarations)
        {
            sb.Append(Indent).Append(declaration.Name).Append(" : ");
            switch (declaration.Spec)
            {
                case StructType structure:
                    sb.Append("STRUCT\n");
                    foreach (VariableDeclaration field in structure.Fields)
                    {
                        Field(sb, field, 2);
                    }

                    sb.Append(Indent).Append("END_STRUCT\n");
                    continue;
                default:
                    sb.Append(TypeText(declaration.Spec));
                    break;
            }

            if (declaration.Initial is not null)
            {
                sb.Append(" := ").Append(Expr(declaration.Initial));
            }

            sb.Append(";\n");
        }

        sb.Append("END_TYPE\n");
    }

    private static void Field(StringBuilder sb, VariableDeclaration variable, int level)
    {
        sb.Append(string.Concat(Enumerable.Repeat(Indent, level))).Append(variable.Name);
        if (variable.Address is not null)
        {
            sb.Append(" AT ").Append(variable.Address);
        }

        sb.Append(" : ").Append(TypeText(variable.Type));
        if (variable.Initial is not null)
        {
            sb.Append(" := ").Append(Expr(variable.Initial));
        }

        sb.Append(";\n");
    }

    private static void Block(StringBuilder sb, VariableBlock block)
    {
        sb.Append(block.Kind switch
        {
            VarKind.Input => "VAR_INPUT",
            VarKind.Output => "VAR_OUTPUT",
            VarKind.Global => "VAR_GLOBAL",
            VarKind.InOut => "VAR_IN_OUT",
            VarKind.External => "VAR_EXTERNAL",
            VarKind.Temp => "VAR_TEMP",
            _ => "VAR",
        });
        if (block.IsConstant)
        {
            sb.Append(" CONSTANT");
        }

        if (block.IsRetain)
        {
            sb.Append(" RETAIN");
        }

        if (block.IsPersistent)
        {
            sb.Append(" PERSISTENT");
        }

        sb.Append('\n');
        foreach (VariableDeclaration variable in block.Variables)
        {
            sb.Append(Indent).Append(variable.Name);
            if (variable.Address is not null)
            {
                sb.Append(" AT ").Append(variable.Address);
            }

            sb.Append(" : ").Append(TypeText(variable.Type));
            if (variable.Initial is not null)
            {
                sb.Append(" := ").Append(Expr(variable.Initial));
            }

            sb.Append(";\n");
        }

        sb.Append("END_VAR\n");
    }

    private static string TypeText(TypeNode type) => type switch
    {
        NamedType named => named.Name,
        ArrayType array => "ARRAY [" + string.Join(", ", array.Dimensions.Select(d => Expr(d.Low) + ".." + Expr(d.High))) + "] OF " + TypeText(array.Element),
        EnumType enumeration => "(" + string.Join(", ", enumeration.Members.Select(m => m.Value is null ? m.Name : m.Name + " := " + Expr(m.Value))) + ")",
        UnsupportedType unsupported => unsupported.Construct switch
        {
            "STRUCT" => "STRUCT END_STRUCT",
            "enumeration" => "()",
            var construct => construct,
        } + " (* not supported: " + unsupported.Construct + " *)",
        _ => string.Empty,
    };

    // ---------------------------------------------------------------- statements

    private static void Statements(StringBuilder sb, IReadOnlyList<Statement> statements, int level)
    {
        foreach (Statement statement in statements)
        {
            Statement(sb, statement, level);
        }
    }

    private static void Line(StringBuilder sb, int level, string text) =>
        sb.Append(string.Concat(Enumerable.Repeat(Indent, level))).Append(text).Append('\n');

    private static void Statement(StringBuilder sb, Statement statement, int level)
    {
        switch (statement)
        {
            case AssignmentStatement assignment:
                Line(sb, level, Expr(assignment.Target) + " := " + Expr(assignment.Value) + ";");
                break;
            case CallStatement call:
                Line(sb, level, Expr(call.Call) + ";");
                break;
            case IfStatement ifStatement:
                for (int i = 0; i < ifStatement.Branches.Count; i++)
                {
                    IfBranch branch = ifStatement.Branches[i];
                    Line(sb, level, (i == 0 ? "IF " : "ELSIF ") + Expr(branch.Condition) + " THEN");
                    Statements(sb, branch.Body, level + 1);
                }

                if (ifStatement.ElseBody is not null)
                {
                    Line(sb, level, "ELSE");
                    Statements(sb, ifStatement.ElseBody, level + 1);
                }

                Line(sb, level, "END_IF;");
                break;
            case CaseStatement caseStatement:
                Line(sb, level, "CASE " + Expr(caseStatement.Selector) + " OF");
                foreach (CaseBranch branch in caseStatement.Branches)
                {
                    Line(sb, level + 1, string.Join(", ", branch.Labels.Select(LabelText)) + ":");
                    Statements(sb, branch.Body, level + 2);
                }

                if (caseStatement.ElseBody is not null)
                {
                    Line(sb, level, "ELSE");
                    Statements(sb, caseStatement.ElseBody, level + 1);
                }

                Line(sb, level, "END_CASE;");
                break;
            case ForStatement forStatement:
                Line(sb, level, "FOR " + forStatement.Counter.FullName + " := " + Expr(forStatement.From) + " TO " + Expr(forStatement.To)
                    + (forStatement.Step is null ? string.Empty : " BY " + Expr(forStatement.Step)) + " DO");
                Statements(sb, forStatement.Body, level + 1);
                Line(sb, level, "END_FOR;");
                break;
            case WhileStatement whileStatement:
                Line(sb, level, "WHILE " + Expr(whileStatement.Condition) + " DO");
                Statements(sb, whileStatement.Body, level + 1);
                Line(sb, level, "END_WHILE;");
                break;
            case RepeatStatement repeat:
                Line(sb, level, "REPEAT");
                Statements(sb, repeat.Body, level + 1);
                Line(sb, level, "UNTIL " + Expr(repeat.Until));
                Line(sb, level, "END_REPEAT;");
                break;
            case ExitStatement:
                Line(sb, level, "EXIT;");
                break;
            case ReturnStatement:
                Line(sb, level, "RETURN;");
                break;
            case EmptyStatement:
                Line(sb, level, ";");
                break;
            case UnsupportedStatement unsupported:
                Line(sb, level, "(* not supported: " + unsupported.Construct + " *)");
                break;
        }
    }

    private static string LabelText(CaseLabel label) =>
        label.To is null ? Expr(label.From) : Expr(label.From) + ".." + Expr(label.To);

    // ---------------------------------------------------------------- expressions

    private static int LevelOf(Expression expression) => expression switch
    {
        BinaryExpression binary => Levels[binary.Operator],
        UnaryExpression => UnaryLevel,
        _ => AtomLevel,
    };

    private static string Wrapped(Expression expression, bool parentheses) =>
        parentheses ? "(" + Expr(expression) + ")" : Expr(expression);

    private static string Expr(Expression expression)
    {
        switch (expression)
        {
            case LiteralExpression literal:
                return literal.Token.Text;
            case NameExpression name:
                return name.FullName;
            case AccessExpression access:
                return string.Join(".", access.Segments.Select(SegmentText)) + (access.Bit is { } bit ? "." + bit.ToString(System.Globalization.CultureInfo.InvariantCulture) : string.Empty);
            case ArrayLiteral literal:
                return "[" + string.Join(", ", literal.Items.Select(item => item.Count is null ? Expr(item.Value) : Expr(item.Count) + "(" + Expr(item.Value) + ")")) + "]";
            case UnaryExpression unary:
                string operand = Wrapped(unary.Operand, LevelOf(unary.Operand) < Levels["**"]);
                return unary.Operator == "NOT" ? "NOT " + operand : unary.Operator + operand;
            case BinaryExpression binary:
                int level = Levels[binary.Operator];
                return Wrapped(binary.Left, LevelOf(binary.Left) < level) + " " + binary.Operator + " "
                    + Wrapped(binary.Right, LevelOf(binary.Right) <= level);
            case CallExpression call:
                return call.Target.FullName + "(" + string.Join(", ", call.Arguments.Select(ArgumentText)) + ")";
            case UnsupportedExpression unsupported:
                return "(* not supported: " + unsupported.Construct + " *)";
        }

        return string.Empty;
    }

    private static string SegmentText(NameSegment segment) =>
        segment.Indices is null ? segment.Name : segment.Name + "[" + string.Join(", ", segment.Indices.Select(Expr)) + "]";

    private static string ArgumentText(CallArgument argument) =>
        argument.Name is null ? Expr(argument.Value) : argument.Name + (argument.IsOutput ? " => " : " := ") + Expr(argument.Value);
}
