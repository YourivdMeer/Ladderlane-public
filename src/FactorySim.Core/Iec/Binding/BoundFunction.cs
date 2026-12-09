namespace FactorySim.Core.Iec;

/// <summary>
/// A function after binding, once for the function (plan 77). <see cref="Slots"/> are the external symbols (slots 0 to <see cref="ExternalCount"/> - 1) followed by
/// the variables of the function: first <see cref="Result"/>, the variable with the name of the function, then what the function declares. A call does not use the
/// slots of the caller: it gets a set of values of its own, filled with the start values, so a function keeps nothing between calls. <see cref="Parameters"/> are its
/// <c>VAR_INPUT</c> variables in the order of the declaration.
/// </summary>
public sealed record BoundFunction(
    string Name,
    IecOrigin Origin,
    IecType ReturnType,
    int ExternalCount,
    IReadOnlyList<VariableSlot> Slots,
    VariableSlot Result,
    IReadOnlyList<VariableSlot> Parameters,
    IReadOnlyList<BoundStatement> Body);
