namespace FactorySim.Core.Iec;

/// <summary>
/// Plan 67: which variables stand on which line of a body, for the small labels behind the lines of the code. It reads the
/// <see cref="IecOrigin"/> of the names in the syntax tree, so a name in a comment is never found, a call such as <c>ABS(x)</c> gives
/// <c>x</c> and not <c>ABS</c>, and a condition or an expression that runs over more than one line puts each name on the line where it
/// stands. Whether a name is a variable is not decided here: the binder knows (a name that is no variable gets no label).
/// </summary>
public static class StWatch
{
    /// <summary>
    /// The names on each line of a body, from the tree: the line (1-based, the line of <see cref="IecOrigin.Line"/>) and the names as they
    /// are written (<c>bRun</c>, <c>IO.iStart</c>) in the order of the text, each once per line. A name that stands twice on a line is
    /// listed once, with its first spelling, and the capitals do not matter. Lines without a name are left out.
    /// </summary>
    public static IReadOnlyDictionary<int, IReadOnlyList<string>> VariablesPerLine(IReadOnlyList<Statement> body)
    {
        var found = new List<(int Line, int Column, string Name)>();
        Statements(body, found);
        var lines = new SortedDictionary<int, IReadOnlyList<string>>();
        foreach (IGrouping<int, (int Line, int Column, string Name)> line in found.GroupBy(f => f.Line))
        {
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach ((int _, int _, string name) in line.OrderBy(f => f.Column))
            {
                if (seen.Add(name))
                {
                    names.Add(name);
                }
            }

            lines[line.Key] = names;
        }

        return lines;
    }

    /// <summary>The names on each line of a text, read with <see cref="StParser.ParseBody"/>. A text with a mistake gives the names of what could be read.</summary>
    public static IReadOnlyDictionary<int, IReadOnlyList<string>> VariablesPerLine(string body, string? pou = null) =>
        VariablesPerLine(StParser.ParseBody(body, pou).Value);

    private static void Statements(IEnumerable<Statement> statements, List<(int, int, string)> found)
    {
        foreach (Statement statement in statements)
        {
            Walk(statement, found);
        }
    }

    private static void Walk(Statement statement, List<(int, int, string)> found)
    {
        switch (statement)
        {
            case AssignmentStatement assignment:
                Walk(assignment.Target, found);
                Walk(assignment.Value, found);
                break;
            case CallStatement call:
                Walk(call.Call, found);
                break;
            case IfStatement branches:
                foreach (IfBranch branch in branches.Branches)
                {
                    Walk(branch.Condition, found);
                    Statements(branch.Body, found);
                }

                if (branches.ElseBody is { } otherwise)
                {
                    Statements(otherwise, found);
                }

                break;
            case CaseStatement choice:
                Walk(choice.Selector, found);
                foreach (CaseBranch branch in choice.Branches)
                {
                    foreach (CaseLabel label in branch.Labels)
                    {
                        Walk(label.From, found);
                        if (label.To is { } to)
                        {
                            Walk(to, found);
                        }
                    }

                    Statements(branch.Body, found);
                }

                if (choice.ElseBody is { } rest)
                {
                    Statements(rest, found);
                }

                break;
            case ForStatement loop:
                Walk(loop.Counter, found);
                Walk(loop.From, found);
                Walk(loop.To, found);
                if (loop.Step is { } step)
                {
                    Walk(step, found);
                }

                Statements(loop.Body, found);
                break;
            case WhileStatement loop:
                Walk(loop.Condition, found);
                Statements(loop.Body, found);
                break;
            case RepeatStatement loop:
                Statements(loop.Body, found);
                Walk(loop.Until, found);
                break;
        }
    }

    /// <summary>The name of the variable behind an access whose indices are all written as numbers (<c>a[2]</c>, <c>m[1,3].x</c>, <c>w</c> for <c>w.3</c>); null when an index is worked out while the program runs.</summary>
    private static string? FixedName(AccessExpression access)
    {
        var text = new System.Text.StringBuilder();
        foreach (NameSegment segment in access.Segments)
        {
            if (text.Length > 0)
            {
                text.Append('.');
            }

            text.Append(segment.Name);
            if (segment.Indices is null)
            {
                continue;
            }

            var numbers = new List<string>();
            foreach (Expression index in segment.Indices)
            {
                string? number = index switch
                {
                    LiteralExpression { Token.Kind: TokenKind.Integer } literal => literal.Token.IntegerValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    UnaryExpression { Operator: "-", Operand: LiteralExpression { Token.Kind: TokenKind.Integer } negative } => "-" + negative.Token.IntegerValue.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    _ => null,
                };
                if (number is null)
                {
                    return null;
                }

                numbers.Add(number);
            }

            text.Append('[').Append(string.Join(',', numbers)).Append(']');
        }

        return text.ToString();
    }

    private static void Walk(Expression expression, List<(int Line, int Column, string Name)> found)
    {
        switch (expression)
        {
            case NameExpression name:
                found.Add((name.Origin.Line, name.Origin.Column, name.FullName));
                break;
            case AccessExpression access:
                // plan 78: an element with fixed indices has a variable of its own (a[2], p[1].x); a bit is read from its variable; an index that is worked out
                // while the program runs has no variable to show, but the names inside the index are looked at
                if (FixedName(access) is { } element)
                {
                    found.Add((access.Origin.Line, access.Origin.Column, element));
                }

                foreach (NameSegment segment in access.Segments)
                {
                    foreach (Expression index in segment.Indices ?? (IReadOnlyList<Expression>)Array.Empty<Expression>())
                    {
                        Walk(index, found);
                    }
                }

                break;
            case UnaryExpression unary:
                Walk(unary.Operand, found);
                break;
            case BinaryExpression binary:
                Walk(binary.Left, found);
                Walk(binary.Right, found);
                break;
            case CallExpression call:
                foreach (CallArgument argument in call.Arguments)          // the target is the function, not a value
                {
                    Walk(argument.Value, found);
                }

                break;
        }
    }
}
