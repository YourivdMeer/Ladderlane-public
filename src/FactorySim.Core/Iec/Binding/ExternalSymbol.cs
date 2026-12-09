namespace FactorySim.Core.Iec;

/// <summary>
/// A variable that comes from outside the program, such as an I/O variable of the scene (<c>IO.iStart</c>) or a variable
/// of a global list. The binder gives each one a slot; C1.5 builds the list from the scene.
/// </summary>
/// <param name="Initial">The value at a cold start (<see cref="bool"/>, <see cref="long"/> or <see cref="double"/>); null for the default of the type. A constant with a start value is worked out where it is used.</param>
/// <param name="StructName">Plan 78: for an element of an array (or a field) that a global variable lays out, the name of that variable (<c>gTable</c> for <c>gTable[2]</c>); null for every other symbol and for the place of the array itself.</param>
/// <param name="FromList">Plan 78: true for a variable of a list of global variables of the project; false for the variables of the scene and for those of a text.</param>
public sealed record ExternalSymbol(string Gvl, string Name, IecType Type, bool IsConstant = false, object? Initial = null, bool IsInput = false, string? StructName = null, bool FromList = false)
{
    public string FullName => Gvl.Length > 0 ? Gvl + "." + Name : Name;

    /// <summary>
    /// The variables of <c>VAR_GLOBAL</c> blocks as symbols of the list <paramref name="gvl"/>, checked like local variables: a type
    /// that does not exist or is not supported, and a start value that does not fit, are reported in <paramref name="diagnostics"/>
    /// (the variable then has <see cref="IecType.Unknown"/>). An <c>AT</c> address is ignored: that binding is for track B.
    /// </summary>
    public static IReadOnlyList<ExternalSymbol> FromBlocks(string gvl, IEnumerable<VariableBlock> blocks, List<IecDiagnostic> diagnostics)
    {
        var checker = new PouBinder(gvl, IecOrigin.At(1, 1, 1), Array.Empty<ExternalSymbol>(), diagnostics);
        var symbols = new List<ExternalSymbol>();
        foreach (VariableBlock block in blocks)
        {
            foreach (VariableDeclaration variable in block.Variables)
            {
                checker.DeclareGlobal(gvl, block, variable, symbols);
            }
        }

        return symbols;
    }
}
