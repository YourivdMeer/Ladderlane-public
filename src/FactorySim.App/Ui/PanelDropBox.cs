using System;
using Godot;

namespace FactorySim.App.Ui;

/// <summary>
/// Plan 42: a row of tiles (or the "new row" place) in the panel designer. A tile dropped on the empty part of the
/// box goes to the end of the row.
/// </summary>
public partial class PanelDropBox : HBoxContainer
{
    /// <summary>Raised with the id of the element that was dropped on the box.</summary>
    public event Action<string>? Dropped;

    public override bool _CanDropData(Vector2 atPosition, Variant data) => data.VariantType == Variant.Type.String;

    public override void _DropData(Vector2 atPosition, Variant data) => Dropped?.Invoke(data.AsString());
}
