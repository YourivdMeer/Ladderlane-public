namespace FactorySim.Core.Iec;

/// <summary>Which constructs the built-in PLC does not support, and whether they are planned for a later version.</summary>
public static class UnsupportedConstructs
{
    private static readonly HashSet<string> Later = new(StringComparer.OrdinalIgnoreCase)
    {
        "FUNCTION", "FUNCTION_BLOCK", "TYPE", "ARRAY", "STRUCT", "enumeration", "VAR_IN_OUT", "VAR_EXTERNAL", "VAR_TEMP",
        "bit access", "[]", "CONTINUE",
    };

    /// <summary>Standard function blocks; they come with C3.</summary>
    public static readonly IReadOnlySet<string> StandardBlocks = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "TON", "TOF", "TP", "R_TRIG", "F_TRIG", "CTU", "CTD", "CTUD", "SR", "RS",
    };

    /// <summary>Types that are not planned.</summary>
    public static readonly IReadOnlySet<string> TypesNotPlanned = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "STRING", "WSTRING", "LINT", "ULINT", "LWORD", "DATE", "TOD", "DT", "DATE_AND_TIME", "TIME_OF_DAY", "LTIME",
    };

    /// <summary>True when the construct comes in a later version, false when it is not planned.</summary>
    public static bool IsPlannedLater(string construct) => Later.Contains(construct);
}
