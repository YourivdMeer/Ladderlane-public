namespace FactorySim.Core.Iec;

/// <summary>What happens when a value of one type goes into another, without a conversion function.</summary>
public enum ConversionKind
{
    /// <summary>The same type, or no difference that matters.</summary>
    Same,

    /// <summary>Into a type that holds everything the first holds (<c>INT</c> to <c>DINT</c>, <c>DINT</c> to <c>REAL</c>): silent.</summary>
    Widen,

    /// <summary>Into a smaller type, or a real into a whole number: a warning.</summary>
    Narrow,

    /// <summary>Between a signed and an unsigned type: a warning.</summary>
    SignChange,

    /// <summary><c>BOOL</c> or <c>TIME</c> to or from something else: an error.</summary>
    Forbidden,
}
