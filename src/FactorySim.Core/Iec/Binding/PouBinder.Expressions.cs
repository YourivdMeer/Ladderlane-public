using System.Globalization;

namespace FactorySim.Core.Iec;

internal sealed partial class PouBinder
{
    private BoundExpression BindExpression(Expression expression) => expression switch
    {
        LiteralExpression literal => BindLiteral(literal),
        NameExpression name => BindName(name),
        AccessExpression access => BindAccess(access),
        UnaryExpression unary => BindUnary(unary),
        BinaryExpression binary => BindBinary(binary),
        CallExpression call => BindCall(call),
        UnsupportedExpression unsupported => Unsupported(unsupported),
        _ => new BoundInvalid(expression.Origin),
    };

    private BoundExpression Unsupported(UnsupportedExpression expression)
    {
        ReportConstruct(expression.Construct, expression.Origin);
        return new BoundInvalid(expression.Origin);
    }

    private BoundExpression BindLiteral(LiteralExpression literal)
    {
        Token token = literal.Token;
        IecOrigin origin = literal.Origin;
        switch (token.Kind)
        {
            case TokenKind.Integer:
            {
                ulong raw = token.IntegerValue;
                IecType? typed = null;
                if (token.TypeName is not null)
                {
                    typed = IecType.FromName(token.TypeName);
                    if (typed is null || typed.Kind is IecTypeKind.Bool or IecTypeKind.Time)
                    {
                        Report(IecCodes.UnknownType, origin, token.TypeName);
                        return new BoundInvalid(origin);
                    }
                }

                if (raw > (ulong)long.MaxValue + (token.Negative ? 1UL : 0UL))
                {
                    Report(IecCodes.LiteralOutOfRange, origin, token.Text, (typed ?? IecType.Dint).Name);
                    return new BoundInvalid(origin);
                }

                long value = token.Negative ? unchecked(-(long)raw) : (long)raw;
                if (typed is null)
                {
                    return new BoundConstant(origin, IecType.LiteralInt, value);
                }

                if (typed.IsReal)
                {
                    return new BoundConstant(origin, typed, (double)value);
                }

                if (!typed.Fits(value))
                {
                    Report(IecCodes.LiteralOutOfRange, origin, value.ToString(CultureInfo.InvariantCulture), typed.Name);
                    return new BoundInvalid(origin);
                }

                return new BoundConstant(origin, typed, value);
            }

            case TokenKind.Real:
            {
                IecType? typed = token.TypeName is null ? null : IecType.FromName(token.TypeName);
                if (token.TypeName is not null && (typed is null || !typed.IsReal))
                {
                    Report(IecCodes.UnknownType, origin, token.TypeName);
                    return new BoundInvalid(origin);
                }

                return new BoundConstant(origin, typed ?? IecType.LiteralReal, token.RealValue);
            }

            case TokenKind.Boolean:
                return new BoundConstant(origin, IecType.Bool, token.BoolValue);
            case TokenKind.Time:
                return new BoundConstant(origin, IecType.Time, token.Milliseconds);
            case TokenKind.String:
                ReportConstruct("STRING", origin);
                return new BoundInvalid(origin);
            default:
                return new BoundInvalid(origin);
        }
    }

    private BoundExpression BindName(NameExpression name)
    {
        if (FindSlot(name) is null)
        {
            // A member of an enumeration (plan 77), or the name of a function used without a call; a variable of that name would have come first.
            if (EnumConstant(name) is { } constant)
            {
                return constant;
            }

            if (name.Parts.Count == 1 && _blocks?.FindFunction(name.Parts[0]) is not null)
            {
                Report(IecCodes.FunctionIsNoValue, name.Origin, name.FullName);
                return new BoundInvalid(name.Origin);
            }
        }

        VariableSlot? slot = ResolveSlot(name);
        return slot is null ? new BoundInvalid(name.Origin) : ValueOf(slot, name.Origin);
    }

    /// <summary>The value of a variable that was found: a constant for a constant with a start value, otherwise the variable; a message (and an invalid value) for what has no value of its own.</summary>
    private BoundExpression ValueOf(VariableSlot slot, IecOrigin origin)
    {
        Use(slot);
        if (slot.Type.IsBlock)
        {
            Report(IecCodes.BlockIsNoValue, origin, slot.FullName);
            return new BoundInvalid(origin);
        }

        if (slot.Type.IsStruct)
        {
            Report(IecCodes.StructIsNoValue, origin, slot.FullName, ExampleField(slot));
            return new BoundInvalid(origin);
        }

        if (slot.Type.IsArray)
        {
            Report(IecCodes.ArrayIsNoValue, origin, slot.FullName, ExampleField(slot));
            return new BoundInvalid(origin);
        }

        if (slot is { IsConstant: true, Initial: not null } && !slot.Type.IsUnknown)
        {
            return new BoundConstant(origin, slot.Type, slot.Initial);
        }

        return new BoundVariable(origin, slot.Type, slot);
    }

    // ---------------------------------------------------------------- operators

    private BoundExpression BindUnary(UnaryExpression unary)
    {
        BoundExpression operand = BindExpression(unary.Operand);
        if (operand.Type.IsUnknown)
        {
            return new BoundInvalid(unary.Origin);
        }

        IecType type = operand.Type;
        bool allowed = unary.Operator == "NOT" ? type.Kind is IecTypeKind.Bool or IecTypeKind.Bits : type.IsNumeric || type.Kind == IecTypeKind.Time;
        if (!allowed)
        {
            Report(IecCodes.OperatorNotApplicable, unary.Origin, unary.Operator, type.Name);
            return new BoundInvalid(unary.Origin);
        }

        if (unary.Operator == "+")
        {
            return operand;
        }

        if (operand is BoundConstant constant)
        {
            object folded = (unary.Operator, constant.Value) switch
            {
                ("NOT", bool b) => !b,
                ("NOT", long l) => TypeRules.Wrap(type, ~l),
                ("-", long l) => TypeRules.Wrap(type, unchecked(-l)),
                ("-", double d) => -d,
                _ => constant.Value,
            };
            return new BoundConstant(unary.Origin, type, folded);
        }

        return new BoundUnary(unary.Origin, type, unary.Operator, operand);
    }

    private BoundExpression BindBinary(BinaryExpression binary)
    {
        BoundExpression left = BindExpression(binary.Left);
        BoundExpression right = BindExpression(binary.Right);
        if (left.Type.IsUnknown || right.Type.IsUnknown)
        {
            return new BoundInvalid(binary.Origin);
        }

        return binary.Operator switch
        {
            "AND" or "OR" or "XOR" => BindLogical(binary, left, right),
            "=" or "<>" or "<" or ">" or "<=" or ">=" => BindComparison(binary, left, right),
            _ => BindArithmetic(binary, left, right),
        };
    }

    private BoundExpression Mismatch(BinaryExpression binary, BoundExpression left, BoundExpression right)
    {
        Report(IecCodes.OperandMismatch, binary.Origin, left.Type.Name, right.Type.Name);
        return new BoundInvalid(binary.Origin);
    }

    private BoundExpression NotApplicable(BinaryExpression binary, IecType type)
    {
        Report(IecCodes.OperatorNotApplicable, binary.Origin, binary.Operator, type.Name);
        return new BoundInvalid(binary.Origin);
    }

    private BoundExpression BindLogical(BinaryExpression binary, BoundExpression left, BoundExpression right)
    {
        IecType type;
        if (left.Type.Kind == IecTypeKind.Bool && right.Type.Kind == IecTypeKind.Bool)
        {
            type = IecType.Bool;
        }
        else if (left.Type.Kind == IecTypeKind.Bits || right.Type.Kind == IecTypeKind.Bits)
        {
            IecType? common = TypeRules.CommonNumeric(left.Type, right.Type);
            if (common is null || common.Kind != IecTypeKind.Bits || left.Type.IsReal || right.Type.IsReal)
            {
                return left.Type.Kind == IecTypeKind.Bool || right.Type.Kind == IecTypeKind.Bool
                    ? Mismatch(binary, left, right)
                    : NotApplicable(binary, left.Type.IsReal ? left.Type : right.Type.IsReal ? right.Type : common ?? left.Type);
            }

            type = common;
        }
        else if (left.Type.Kind == IecTypeKind.Bool || right.Type.Kind == IecTypeKind.Bool)
        {
            return left.Type.IsNumeric || right.Type.IsNumeric ? Mismatch(binary, left, right) : NotApplicable(binary, left.Type.Kind == IecTypeKind.Bool ? right.Type : left.Type);
        }
        else
        {
            return NotApplicable(binary, left.Type);
        }

        return Combine(binary, type, type, left, right);
    }

    private BoundExpression BindComparison(BinaryExpression binary, BoundExpression left, BoundExpression right)
    {
        IecType lt = left.Type;
        IecType rt = right.Type;
        IecType operands;
        if (lt.IsEnum || rt.IsEnum)
        {
            // An enumeration is compared with a member of the same enumeration, for equal or not equal only (plan 77).
            if (lt != rt)
            {
                return Mismatch(binary, left, right);
            }

            return binary.Operator is "=" or "<>" ? Combine(binary, IecType.Bool, lt, left, right) : NotApplicable(binary, lt);
        }

        if (lt.Kind == rt.Kind && lt.Kind is IecTypeKind.Bool or IecTypeKind.Time)
        {
            if (lt.Kind == IecTypeKind.Bool && binary.Operator is not ("=" or "<>"))
            {
                return NotApplicable(binary, lt);
            }

            operands = lt;
        }
        else if (lt.IsNumeric && rt.IsNumeric)
        {
            operands = TypeRules.CommonNumeric(lt, rt)!;
        }
        else
        {
            return Mismatch(binary, left, right);
        }

        return Combine(binary, IecType.Bool, operands, left, right);
    }

    private BoundExpression BindArithmetic(BinaryExpression binary, BoundExpression left, BoundExpression right)
    {
        string op = binary.Operator;
        IecType lt = left.Type;
        IecType rt = right.Type;
        if (lt.IsEnum || rt.IsEnum)
        {
            return NotApplicable(binary, lt.IsEnum ? lt : rt);
        }

        if (lt.IsNumeric && rt.IsNumeric)
        {
            if (op == "MOD" && (lt.IsReal || rt.IsReal))
            {
                return NotApplicable(binary, lt.IsReal ? lt : rt);
            }

            IecType common = TypeRules.CommonNumeric(lt, rt)!;
            if (op == "**")
            {
                common = lt == IecType.Lreal || rt == IecType.Lreal ? IecType.Lreal : lt.IsLiteral && rt.IsLiteral ? IecType.LiteralReal : IecType.Real;
            }

            return Combine(binary, common, common, left, right);
        }

        if (lt.Kind == IecTypeKind.Time || rt.Kind == IecTypeKind.Time)
        {
            bool bothTime = lt.Kind == rt.Kind;
            if (bothTime && op is "+" or "-")
            {
                return Combine(binary, IecType.Time, IecType.Time, left, right);
            }

            if (op == "*" && (lt.Kind == IecTypeKind.Time && rt.IsInteger || lt.IsInteger && rt.Kind == IecTypeKind.Time))
            {
                return CombineTime(binary, left, right);
            }

            if (op == "/" && lt.Kind == IecTypeKind.Time && rt.IsInteger)
            {
                return CombineTime(binary, left, right);
            }

            return bothTime ? NotApplicable(binary, IecType.Time) : Mismatch(binary, left, right);
        }

        return lt.Kind == IecTypeKind.Bool && rt.Kind == IecTypeKind.Bool ? NotApplicable(binary, IecType.Bool) : Mismatch(binary, left, right);
    }

    private BoundExpression CombineTime(BinaryExpression binary, BoundExpression left, BoundExpression right)
    {
        BoundExpression l = left.Type.IsInteger ? Coerce(left, IecType.Dint) : left;
        BoundExpression r = right.Type.IsInteger ? Coerce(right, IecType.Dint) : right;
        if (l is BoundInvalid || r is BoundInvalid)
        {
            return new BoundInvalid(binary.Origin);
        }

        return (BoundExpression?)Fold(binary.Origin, IecType.Time, binary.Operator, l, r) ?? new BoundBinary(binary.Origin, IecType.Time, binary.Operator, l, r);
    }

    /// <summary>A literal with no type of its own becomes a concrete type once a calculation needs one.</summary>
    private static IecType ConcreteType(IecType type) => type.Kind switch
    {
        IecTypeKind.LiteralInt => IecType.Dint,
        IecTypeKind.LiteralReal => IecType.Real,
        _ => type,
    };

    /// <summary>Brings both sides into <paramref name="operands"/>, works the result out when both are constants, and otherwise builds the node.</summary>
    private BoundExpression Combine(BinaryExpression binary, IecType result, IecType operands, BoundExpression left, BoundExpression right)
    {
        BoundExpression l = Coerce(left, operands);
        BoundExpression r = Coerce(right, operands);
        if (l is BoundInvalid || r is BoundInvalid)
        {
            return new BoundInvalid(binary.Origin);
        }

        if (Fold(binary.Origin, result, binary.Operator, l, r) is { } folded)
        {
            return folded;
        }

        // Not worked out here (a division by zero): no untyped number may stay in the tree, so the sides get a real type.
        if (operands.IsLiteral)
        {
            operands = ConcreteType(operands);
            l = Coerce(l, operands);
            r = Coerce(r, operands);
            result = result.IsLiteral ? operands : result;
        }

        return new BoundBinary(binary.Origin, result, binary.Operator, l, r);
    }

    /// <summary>The value of an operator on two constants, or null when it cannot be worked out here (a division by zero is left to the running program).</summary>
    private static BoundConstant? Fold(IecOrigin origin, IecType type, string op, BoundExpression left, BoundExpression right)
    {
        if (left is not BoundConstant a || right is not BoundConstant b)
        {
            return null;
        }

        object? value = null;
        if (a.Value is bool p && b.Value is bool q)
        {
            value = op switch { "AND" => p && q, "OR" => p || q, "XOR" => p ^ q, "=" => p == q, "<>" => p != q, _ => null };
        }
        else if (a.Value is double || b.Value is double)
        {
            double x = ToDouble(a.Value);
            double y = ToDouble(b.Value);
            value = op switch
            {
                "+" => x + y,
                "-" => x - y,
                "*" => x * y,
                "/" => y == 0 ? null : x / y,
                "**" => Math.Pow(x, y),
                "=" => x == y,
                "<>" => x != y,
                "<" => x < y,
                ">" => x > y,
                "<=" => x <= y,
                ">=" => x >= y,
                _ => null,
            };
            if (value is double d && type == IecType.Real)
            {
                value = (double)(float)d;
            }
        }
        else if (a.Value is long x && b.Value is long y)
        {
            value = op switch
            {
                "+" => unchecked(x + y),
                "-" => unchecked(x - y),
                "*" => unchecked(x * y),
                "/" => y == 0 || (x == long.MinValue && y == -1) ? null : x / y,
                "MOD" => y == 0 || y == -1 ? (y == 0 ? null : 0L) : x % y,
                "AND" => x & y,
                "OR" => x | y,
                "XOR" => x ^ y,
                "=" => x == y,
                "<>" => x != y,
                "<" => x < y,
                ">" => x > y,
                "<=" => x <= y,
                ">=" => x >= y,
                _ => null,
            };
            if (value is long whole)
            {
                value = TypeRules.Wrap(type, whole);
            }
        }

        return value is null ? null : new BoundConstant(origin, type, value);
    }

    private static double ToDouble(object value) => value switch { double d => d, long l => l, bool b => b ? 1 : 0, _ => 0 };
}
