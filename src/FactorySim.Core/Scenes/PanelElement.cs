using FactorySim.Core.Tags;

namespace FactorySim.Core.Scenes;

/// <summary>
/// One element of the operator panel: a control or indicator with its own tag and no 3D part.
/// The name is also the name of its tag.
/// </summary>
/// <param name="Label">The text on the panel; null means the name.</param>
/// <param name="Color">One of <see cref="PanelColors.All"/>; null means the default of the kind.</param>
/// <param name="Start">Knob: the value it starts on and returns to at a reset (0 to 1000).</param>
/// <param name="Decimals">Display: number of decimals.</param>
public sealed record PanelElement(string Id, PanelElementKind Kind, string Name, string? Label = null, string? Color = null,
    int Start = 0, int Decimals = 0)
{
    public string DisplayLabel => Label ?? Name;

    /// <summary>The colour on the panel; an emergency stop is always red.</summary>
    public string EffectiveColor => Kind == PanelElementKind.Estop ? PanelColors.Red : Color ?? PanelColors.DefaultFor(Kind);

    /// <summary>True for the kinds that have a colour setting.</summary>
    public bool HasColor => Kind is PanelElementKind.Button or PanelElementKind.Switch or PanelElementKind.Lamp;

    /// <summary>The tag of the element: direction, type and range as for the matching 3D part.</summary>
    public TagDefinition Tag => Kind switch
    {
        PanelElementKind.Lamp => new TagDefinition(Name, TagDirection.Actuator),
        PanelElementKind.Knob => new TagDefinition(Name, TagDirection.Sensor, TagKind.Int, Min: 0, Max: KnobLogic.Maximum),
        PanelElementKind.Display => new TagDefinition(Name, TagDirection.Actuator, TagKind.Int),
        _ => new TagDefinition(Name, TagDirection.Sensor),
    };
}

/// <summary>The colours of a panel element.</summary>
public static class PanelColors
{
    public const string Green = "green";
    public const string Red = "red";
    public const string Yellow = "yellow";
    public const string Blue = "blue";
    public const string White = "white";

    public static readonly IReadOnlyList<string> All = new[] { Green, Red, Yellow, Blue, White };

    public static string DefaultFor(PanelElementKind kind) => kind switch
    {
        PanelElementKind.Switch => White,
        PanelElementKind.Estop => Red,
        _ => Green,
    };
}
