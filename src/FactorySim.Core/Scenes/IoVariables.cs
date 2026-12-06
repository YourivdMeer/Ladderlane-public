using System.Text;
using FactorySim.Core.Iec;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Scenes;

/// <summary>
/// The tags of a scene as the I/O variables of the built-in PLC. The names come from the tag map; <see cref="GvlExport"/> uses
/// the same function, so the export for CODESYS and the built-in PLC always have the same names.
/// </summary>
public static class IoVariables
{
    /// <summary>The list of a name without a point.</summary>
    public const string DefaultGvl = "IO";

    /// <summary>
    /// One variable per tag: the inputs of the PLC first, then the outputs, each by address. A name that is already taken (not
    /// case-sensitive) gets a number behind it; plan 43 keeps names unique, so that is only a safety net.
    /// </summary>
    public static IReadOnlyList<IoVariable> Build(IEnumerable<IoPoint> points)
    {
        IoPoint[] all = points.ToArray();
        var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var variables = new List<IoVariable>();
        foreach (IoPoint point in IoList.PlcInputs(all).Concat(IoList.PlcOutputs(all)))
        {
            (string gvl, string given) = Split(point);
            string name = Unique(given, used);
            variables.Add(new IoVariable(
                gvl, name, IoList.IecType(point.Tag), point.Tag.Direction == TagDirection.Sensor, point, IoAssignment.VariableProblem(name)));
        }

        return variables;
    }

    /// <summary>
    /// The variables the binder gets. A variable with an invalid name is left out and reported in <paramref name="diagnostics"/>
    /// (<see cref="IecCodes.IoVariableInvalid"/>) instead of causing a vague parser error.
    /// </summary>
    public static IReadOnlyList<ExternalSymbol> ToSymbols(IEnumerable<IoVariable> variables, List<IecDiagnostic> diagnostics)
    {
        var symbols = new List<ExternalSymbol>();
        foreach (IoVariable variable in variables)
        {
            if (variable.Error is not null)
            {
                diagnostics.Add(new IecDiagnostic(
                    IecCodes.IoVariableInvalid, IecCodes.DefaultSeverity(IecCodes.IoVariableInvalid), IecOrigin.At(1, 1, 1),
                    new object?[] { variable.FullName, variable.Error }));
                continue;
            }

            IecType type = variable.Type == "INT" ? IecType.Int : IecType.Bool;
            symbols.Add(new ExternalSymbol(variable.Gvl, variable.Name, type, false, null, variable.IsInput));
        }

        return symbols;
    }

    /// <summary>
    /// What is new, gone, renamed or of another type. A variable of a part is found again by the part and the signal; a tag without
    /// a part (the simulator, the operator panel) by its tag name, so it can only be new or gone.
    /// </summary>
    public static IoDiff Diff(IReadOnlyList<IoVariable> old, IReadOnlyList<IoVariable> now)
    {
        Dictionary<string, IoVariable> before = Index(old);
        Dictionary<string, IoVariable> after = Index(now);
        var added = new List<IoVariable>();
        var renamed = new List<(IoVariable, IoVariable)>();
        var typeChanged = new List<(IoVariable, IoVariable)>();
        foreach (IoVariable variable in now)
        {
            if (!ReferenceEquals(after[KeyOf(variable)], variable) || !before.TryGetValue(KeyOf(variable), out IoVariable? previous))
            {
                added.Add(variable);
                continue;
            }

            if (!string.Equals(previous.FullName, variable.FullName, StringComparison.OrdinalIgnoreCase))
            {
                renamed.Add((previous, variable));
            }

            if (previous.Type != variable.Type)
            {
                typeChanged.Add((previous, variable));
            }
        }

        List<IoVariable> removed = old.Where(variable => !ReferenceEquals(before[KeyOf(variable)], variable) || !after.ContainsKey(KeyOf(variable))).ToList();
        return new IoDiff(added, removed, renamed, typeChanged);
    }

    private static Dictionary<string, IoVariable> Index(IEnumerable<IoVariable> variables)
    {
        var index = new Dictionary<string, IoVariable>(StringComparer.Ordinal);
        foreach (IoVariable variable in variables)
        {
            index.TryAdd(KeyOf(variable), variable);
        }

        return index;
    }

    private static string KeyOf(IoVariable variable) =>
        variable.ItemId is { } item ? "item:" + item + "\n" + variable.Signal : "tag:" + variable.TagName;

    /// <summary>The list and the name of a tag: from the tag map, or made from the tag name when the tag has none.</summary>
    private static (string Gvl, string Name) Split(IoPoint point)
    {
        string? given = point.Tag.Variable?.Trim();
        if (!string.IsNullOrEmpty(given))
        {
            int dot = given.IndexOf('.');
            return dot < 0 ? (DefaultGvl, given) : (given[..dot], given[(dot + 1)..]);
        }

        var name = new StringBuilder(point.Tag.Direction == TagDirection.Sensor ? "i" : "o");
        bool upper = true;
        foreach (char c in point.Tag.Name)
        {
            if (char.IsLetterOrDigit(c) && c < 128)
            {
                name.Append(upper ? char.ToUpperInvariant(c) : c);
                upper = false;
            }
            else
            {
                upper = true;
            }
        }

        return (DefaultGvl, name.ToString());
    }

    private static string Unique(string name, HashSet<string> used)
    {
        string candidate = name;
        for (int number = 2; !used.Add(candidate); number++)
        {
            candidate = name + number;
        }

        return candidate;
    }
}
