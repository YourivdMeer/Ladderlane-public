namespace FactorySim.Core.Iec;

/// <summary>
/// The call of a function of the project, as a value (plan 77). <see cref="Arguments"/> has one entry for each of the parameters of the function, in the order
/// of its declaration, already in the type of the parameter; a parameter that is left out (a call with names) is null and keeps its start value.
/// All arguments are worked out first, in the frame of the caller, before the function runs.
/// </summary>
public sealed record BoundFunctionCall(IecOrigin Origin, IecType Type, BoundFunction Function, IReadOnlyList<BoundExpression?> Arguments) : BoundExpression(Origin, Type);
