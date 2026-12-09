namespace FactorySim.Core.Iec;

/// <summary>
/// The fixed place of one variable in the running program. Slots 0 to <c>ExternalCount - 1</c> are the external symbols (the
/// I/O variables), the rest are the variables of the program. At scan time a variable is reached by its <see cref="Index"/>, never by name.
/// </summary>
/// <param name="Initial">The value at a cold start: a <see cref="bool"/>, a <see cref="long"/> (whole numbers, bit rows and TIME in milliseconds) or a <see cref="double"/>. Null for a variable of an unknown type, and for the place of an instance of a function block.</param>
/// <param name="Kind">Plan 76: the kind of block the variable was declared in (<c>VAR_INPUT</c> and so on); <see cref="VarKind.Global"/> for an external symbol.</param>
/// <param name="Instance">
/// Plan 76: for a variable that an instance of a function block lays out in the slots of its owner, the name of that instance
/// (<c>tonPush</c>, or <c>a.b</c> for an instance inside an instance); null for every other variable. The variable is then called
/// <c>tonPush.ET</c>, and the place of the instance itself (a slot with the type of the block, that holds no value) comes just before it.
/// </param>
/// <param name="StructName">
/// Plan 77: for a slot that a structure variable lays out (a field, or a structure inside it), the name of that variable (<c>l</c> for <c>l.a.x</c>); null for every other
/// variable, and for the place of the structure itself. The place is a slot with the type of the structure and no value, and the fields follow it in the order of
/// the declaration, a structure inside a structure with a place of its own: <c>l</c>, <c>l.a</c>, <c>l.a.x</c>, <c>l.a.y</c>, <c>l.b</c>, and so on.
/// </param>
/// <param name="FromList">Plan 78: true for an external slot that a list of global variables of the project lays out (not for a variable of the scene); such a slot is an ordinary variable of the program that every unit shares.</param>
public sealed record VariableSlot(
    int Index,
    string Name,
    string Gvl,
    IecType Type,
    bool IsExternal,
    bool IsConstant,
    object? Initial,
    IecOrigin? Origin,
    bool IsInput = false,
    VarKind Kind = VarKind.Local,
    string? Instance = null,
    string? StructName = null,
    bool FromList = false)
{
    /// <summary>
    /// True for a variable of an instance that can be used from outside the block: an input or an output of an instance that is declared
    /// directly in the unit that uses it. The rest of an instance (<c>VAR</c>, <c>VAR_TEMP</c>, <c>VAR_IN_OUT</c>, and everything in an instance
    /// inside an instance) is private to the block.
    /// </summary>
    public bool IsPublicMember => Instance is not null && !Instance.Contains('.', StringComparison.Ordinal) && Kind is VarKind.Input or VarKind.Output;

    /// <summary><c>IO.iStart</c> for a variable in a global list, the name alone otherwise.</summary>
    public string FullName => Gvl.Length > 0 ? Gvl + "." + Name : Name;
}
