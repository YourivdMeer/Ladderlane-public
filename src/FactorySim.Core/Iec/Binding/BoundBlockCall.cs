namespace FactorySim.Core.Iec;

/// <summary>
/// The call of an instance, <c>inst(IN := x, Q =&gt; y);</c>. <see cref="Before"/> is the work in the frame of the caller before the block runs
/// (the values of the inputs and of the <c>VAR_IN_OUT</c> variables go into the variables of the instance), then <see cref="Block"/> runs on
/// the variables of the instance, then <see cref="After"/> (the outputs, and the <c>VAR_IN_OUT</c> variables, go back to the caller).
/// <see cref="FirstSlot"/> is the slot, in the slots of the caller, of the first variable that the instance lays out; the block runs with a frame base
/// of <c>FirstSlot - Block.ExternalCount</c> added to the current one, so a slot of the block that is not external is found at its
/// <see cref="VariableSlot.Index"/> plus the base.
/// </summary>
public sealed record BoundBlockCall(
    IecOrigin Origin,
    BoundFunctionBlock Block,
    int FirstSlot,
    IReadOnlyList<BoundStatement> Before,
    IReadOnlyList<BoundStatement> After) : BoundStatement(Origin);
