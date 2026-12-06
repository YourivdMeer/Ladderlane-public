namespace FactorySim.Core.Iec;

/// <summary>The kind of a <c>VAR</c> block. The binder reports <see cref="InOut"/>, <see cref="External"/> and <see cref="Temp"/> as not supported.</summary>
public enum VarKind
{
    Local,
    Input,
    Output,
    Global,
    InOut,
    External,
    Temp,
}
