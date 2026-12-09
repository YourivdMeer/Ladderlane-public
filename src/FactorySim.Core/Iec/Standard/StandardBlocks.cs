namespace FactorySim.Core.Iec;

/// <summary>
/// The standard function blocks of the built-in PLC (plan 79): <c>TON</c>, <c>TOF</c>, <c>TP</c>, <c>CTU</c>, <c>CTD</c>, <c>CTUD</c>, <c>R_TRIG</c>, <c>F_TRIG</c>, <c>SR</c> and
/// <c>RS</c>. They are own implementations, written from the behaviour a PLC programmer expects of these names; nothing is taken from a library or from the text of the
/// standard. Every project run knows them by name (not case-sensitive) before it binds a unit, so a unit of the project cannot have one of these names.
/// </summary>
public static class StandardBlocks
{
    private static readonly StandardBlock[] Blocks =
    {
        new TonBlock(), new TofBlock(), new TpBlock(), new CtuBlock(), new CtdBlock(), new CtudBlock(),
        new RTrigBlock(), new FTrigBlock(), new SrBlock(), new RsBlock(),
    };

    private static readonly Dictionary<string, StandardBlock> ByName = Blocks.ToDictionary(b => b.Name, StringComparer.OrdinalIgnoreCase);

    /// <summary>Standard blocks of the norm that the built-in PLC does not have and does not plan (<c>N003</c>).</summary>
    public static readonly IReadOnlySet<string> NotAvailable = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "RTC", "SEMA",
    };

    /// <summary>All ten, in the order of the table of the design.</summary>
    public static IReadOnlyList<StandardBlock> All => Blocks;

    /// <summary>The block with this name (not case-sensitive), or null.</summary>
    public static StandardBlock? Find(string name) => ByName.GetValueOrDefault(name);

    /// <summary>True when the name is the name of a standard block of the built-in PLC.</summary>
    public static bool Contains(string name) => ByName.ContainsKey(name);

    /// <summary>The key of the language files for the description of a block: <c>plcblock.TON.description</c>.</summary>
    public static string DescriptionKey(string name) => "plcblock." + name.ToUpperInvariant() + ".description";
}
