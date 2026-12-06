using System;
using Godot;

namespace FactorySim.App.Ui;

/// <summary>
/// Plan 42: one tile in a row of the panel designer. Click selects it; dragging it onto another tile puts it in front
/// of that tile, also in another row.
/// </summary>
public partial class PanelTile : Button
{
    /// <summary>The id of the element that this tile stands for.</summary>
    public string ElementId { get; init; } = string.Empty;

    /// <summary>Raised with the id of the element that was dropped on this tile.</summary>
    public event Action<string>? Dropped;

    public override Variant _GetDragData(Vector2 atPosition)
    {
        SetDragPreview(new Label { Text = Text });
        return ElementId;
    }

    public override bool _CanDropData(Vector2 atPosition, Variant data) =>
        data.VariantType == Variant.Type.String && data.AsString() != ElementId;

    public override void _DropData(Vector2 atPosition, Variant data) => Dropped?.Invoke(data.AsString());
}
