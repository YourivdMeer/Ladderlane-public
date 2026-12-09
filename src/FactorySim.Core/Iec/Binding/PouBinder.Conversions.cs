using System.Globalization;

namespace FactorySim.Core.Iec;

internal sealed partial class PouBinder
{
    /// <summary>A value that goes into a variable, a start value or a bound: a warning when it narrows or changes sign.</summary>
    private BoundExpression ConvertForAssignment(BoundExpression expression, IecType target) => Convert(expression, target, true);

    /// <summary>A value brought into the type of a calculation: only what widens is silent, but a number that does not fit is still an error.</summary>
    private BoundExpression Coerce(BoundExpression expression, IecType target) => Convert(expression, target, false);

    private BoundExpression Convert(BoundExpression expression, IecType target, bool warn)
    {
        if (expression.Type.IsUnknown || target.IsUnknown)
        {
            return expression;
        }

        if (expression is BoundConstant { Type.IsLiteral: true } literal)
        {
            return ConvertLiteral(literal, target, warn);
        }

        if (expression.Type == target)
        {
            return expression;
        }

        switch (TypeRules.Classify(expression.Type, target))
        {
            case ConversionKind.Forbidden when expression.Type.IsEnum || target.IsEnum:
                Report(IecCodes.EnumMismatch, expression.Origin, expression.Type.Name, target.Name, EnumExample(target.IsEnum ? target : expression.Type));
                return new BoundInvalid(expression.Origin);
            case ConversionKind.Forbidden when expression.Type.IsArray || target.IsArray:
                Report(IecCodes.ArrayTypeMismatch, expression.Origin, expression.Type.Name, target.Name);
                return new BoundInvalid(expression.Origin);
            case ConversionKind.Forbidden when expression.Type.IsStruct || target.IsStruct:
                Report(IecCodes.StructTypeMismatch, expression.Origin, expression.Type.Name, target.Name);
                return new BoundInvalid(expression.Origin);
            case ConversionKind.Forbidden:
                Report(IecCodes.NotConvertible, expression.Origin, expression.Type.Name, target.Name, TypeRules.ConversionFunction(expression.Type, target));
                return new BoundInvalid(expression.Origin);
            case ConversionKind.Narrow or ConversionKind.SignChange when warn:
                Report(IecCodes.ImplicitNarrowing, expression.Origin, expression.Type.Name, target.Name, TypeRules.ConversionFunction(expression.Type, target));
                break;
        }

        return MakeConversion(expression, target);
    }

    private BoundExpression ConvertLiteral(BoundConstant literal, IecType target, bool warn)
    {
        IecOrigin origin = literal.Origin;
        if (target.IsEnum)
        {
            Report(IecCodes.EnumMismatch, origin, literal.Type.Name, target.Name, EnumExample(target));
            return new BoundInvalid(origin);
        }

        if (target.IsStruct)
        {
            Report(IecCodes.StructTypeMismatch, origin, literal.Type.Name, target.Name);
            return new BoundInvalid(origin);
        }

        if (target.IsArray)
        {
            Report(IecCodes.ArrayTypeMismatch, origin, literal.Type.Name, target.Name);
            return new BoundInvalid(origin);
        }

        if (target.Kind is IecTypeKind.Bool or IecTypeKind.Time)
        {
            Report(IecCodes.NotConvertible, origin, literal.Type.Name, target.Name, TypeRules.ConversionFunction(literal.Type, target));
            return new BoundInvalid(origin);
        }

        if (target.IsReal)
        {
            return new BoundConstant(origin, target, literal.Value is long whole ? (double)whole : (double)literal.Value);
        }

        long value;
        if (literal.Value is double real)
        {
            if (warn)
            {
                Report(IecCodes.ImplicitNarrowing, origin, "REAL", target.Name, TypeRules.ConversionFunction(IecType.Real, target));
            }

            if (double.IsNaN(real) || Math.Abs(real) > 9e18)
            {
                Report(IecCodes.LiteralOutOfRange, origin, real.ToString(CultureInfo.InvariantCulture), target.Name);
                return new BoundInvalid(origin);
            }

            value = (long)Math.Truncate(real);
        }
        else
        {
            value = (long)literal.Value;
        }

        if (!target.Fits(value))
        {
            Report(IecCodes.LiteralOutOfRange, origin, value.ToString(CultureInfo.InvariantCulture), target.Name);
            return new BoundInvalid(origin);
        }

        return new BoundConstant(origin, target, value);
    }

    private static BoundExpression MakeConversion(BoundExpression expression, IecType target) =>
        expression is BoundConstant constant
            ? new BoundConstant(expression.Origin, target, ConvertValue(constant.Value, target))
            : new BoundConversion(expression.Origin, target, expression);

    /// <summary>A constant value in the representation of another type (<see cref="bool"/>, <see cref="long"/> or <see cref="double"/>).</summary>
    private static object ConvertValue(object value, IecType to)
    {
        switch (to.Kind)
        {
            case IecTypeKind.Bool:
                return value switch { bool b => b, long l => l != 0, double d => d != 0, _ => false };
            case IecTypeKind.Real:
                double real = value switch { bool b => b ? 1.0 : 0.0, long l => l, double d => d, _ => 0.0 };
                return to == IecType.Real ? (double)(float)real : real;
            case IecTypeKind.Time:
                return value switch { bool b => b ? 1L : 0L, long l => l, double d => TruncateToLong(d), _ => 0L };
            default:
                long whole = value switch { bool b => b ? 1L : 0L, long l => l, double d => TruncateToLong(d), _ => 0L };
                return TypeRules.Wrap(to, whole);
        }
    }

    private static long TruncateToLong(double value) =>
        double.IsNaN(value) ? 0 : value >= 9.2e18 ? long.MaxValue : value <= -9.2e18 ? long.MinValue : (long)Math.Truncate(value);
}
