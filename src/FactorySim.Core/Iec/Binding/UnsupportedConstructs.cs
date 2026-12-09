namespace FactorySim.Core.Iec;

/// <summary>Which constructs the built-in PLC does not support, and whether they are planned for a later version.</summary>
public static class UnsupportedConstructs
{
    private static readonly HashSet<string> Later = new(StringComparer.OrdinalIgnoreCase)
    {
        "FUNCTION_BLOCK", "VAR_IN_OUT", "VAR_EXTERNAL CONSTANT", "VAR_TEMP", "CONTINUE",
        "ARRAY OF function block", "function block in a global list",
    };

    /// <summary>Types that are not planned.</summary>
    public static readonly IReadOnlySet<string> TypesNotPlanned = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "STRING", "WSTRING", "LINT", "ULINT", "LWORD", "DATE", "TOD", "DT", "DATE_AND_TIME", "TIME_OF_DAY", "LTIME",
    };

    /// <summary>True when the construct comes in a later version, false when it is not planned.</summary>
    public static bool IsPlannedLater(string construct) => Later.Contains(construct);
}
