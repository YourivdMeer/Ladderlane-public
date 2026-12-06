namespace FactorySim.Core.Scenes;

/// <summary>
/// One tag of the scene as a variable of the built-in PLC: the name a program writes (<c>IO.iStart</c>), its list, type and direction,
/// and the tag and scene item it stands for.
/// </summary>
/// <param name="Gvl">The list the name lives in: what stands before the point in the tag map, <c>IO</c> without a point.</param>
/// <param name="Name">The name inside the list.</param>
/// <param name="Type"><c>BOOL</c> or <c>INT</c>.</param>
/// <param name="IsInput">True for an input of the PLC (a sensor of the scene); the program may only read it.</param>
/// <param name="Point">The tag with the part it belongs to.</param>
/// <param name="Error">Why the name cannot be used as an IEC name; null when it is fine.</param>
public sealed record IoVariable(string Gvl, string Name, string Type, bool IsInput, IoPoint Point, string? Error)
{
    public string FullName => Gvl + "." + Name;

    public string TagName => Point.Tag.Name;

    public string? ItemId => Point.ItemId;

    public string Signal => Point.Signal;
}
