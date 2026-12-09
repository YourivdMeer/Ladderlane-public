namespace FactorySim.Core;

/// <summary>
/// What a remover counts an item as (plan 83): the two standard boxes by height, anything else as <see cref="Other"/>.
/// The same rule as the counters of the remover part, so the production figures and the part always agree.
/// </summary>
public enum ItemClass
{
    /// <summary>A standard box of the low height.</summary>
    Low,

    /// <summary>A standard box of the high height.</summary>
    High,

    /// <summary>Any other item, such as a pallet or an item the emitter was set to.</summary>
    Other,
}

/// <summary>Classifying an item, and the names of the classes in an assignment file.</summary>
public static class ItemClasses
{
    /// <summary>
    /// The class of an item. Only a standard box (an item without a library model of its own) is low or high; an emitter that is
    /// set to put <c>box_low</c> or <c>box_high</c> on the line as a library item makes <see cref="ItemClass.Other"/>.
    /// </summary>
    public static ItemClass Of(BoxKind kind, bool isStandardBox) =>
        !isStandardBox ? ItemClass.Other : kind == BoxKind.High ? ItemClass.High : ItemClass.Low;

    /// <summary>The name in a file: <c>low</c>, <c>high</c> or <c>other</c>.</summary>
    public static string Name(ItemClass kind) => kind switch
    {
        ItemClass.Low => "low",
        ItemClass.High => "high",
        _ => "other",
    };

    /// <summary>Reads a name from <see cref="Name"/>, exactly as written (lowercase).</summary>
    public static bool TryParse(string? name, out ItemClass kind)
    {
        foreach (ItemClass candidate in Enum.GetValues<ItemClass>())
        {
            if (name == Name(candidate))
            {
                kind = candidate;
                return true;
            }
        }

        kind = default;
        return false;
    }
}
