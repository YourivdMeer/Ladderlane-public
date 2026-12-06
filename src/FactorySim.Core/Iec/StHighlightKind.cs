namespace FactorySim.Core.Iec;

/// <summary>What a piece of ST source is, for its colour. Names, symbols and white space have no kind: they keep the normal colour.</summary>
public enum StHighlightKind
{
    Keyword,
    Type,
    Number,
    String,
    Comment,
    IoVariable,
    Error,
}
