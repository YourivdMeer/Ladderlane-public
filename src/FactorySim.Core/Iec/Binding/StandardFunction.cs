namespace FactorySim.Core.Iec;

/// <summary>The signature of a standard function: how many arguments it takes and, for a conversion, between which types.</summary>
public sealed record StandardFunction(string Name, StandardFunctionKind Kind, int MinArguments, int MaxArguments, IecType? From = null, IecType? To = null)
{
    /// <summary>How many arguments, as text for a message: <c>2</c> or <c>2-8</c>.</summary>
    public string ArgumentText => MinArguments == MaxArguments ? MinArguments.ToString() : MinArguments + "-" + MaxArguments;
}
