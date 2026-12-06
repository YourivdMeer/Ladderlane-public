using FactorySim.Core.Settings;
using Godot;

namespace FactorySim.App.Ui;

/// <summary>
/// Plan 42: the operator panel in a window of its own, so it can stand next to the simulation on a second screen.
/// The window only holds the controls that the HUD moves into it (<see cref="FixedHost"/> for Start, Stop and the run
/// lamp, <see cref="ViewHost"/> for the rows). Keys typed here never reach the main window: the viewport of this window
/// has its own input.
/// </summary>
public partial class PanelWindow : Window
{
    /// <summary>Where the Start and Stop buttons and the run lamp go.</summary>
    public HBoxContainer FixedHost { get; } = new();

    /// <summary>Where the rows of the panel go.</summary>
    public VBoxContainer ViewHost { get; } = new();

    public PanelWindow()
    {
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;      // shown by Popup; ForceNative cannot change on a visible window
        ForceNative = true;
        WrapControls = true;
        Exclusive = false;
        Transient = false;
        MinSize = new Vector2I(240, 80);
        Size = new Vector2I(520, 160);

        var background = new PanelContainer();
        background.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        var margin = new MarginContainer();
        foreach (string side in new[] { "margin_left", "margin_right", "margin_top", "margin_bottom" })
        {
            margin.AddThemeConstantOverride(side, 10);
        }

        var column = new VBoxContainer();
        column.AddThemeConstantOverride("separation", 8);
        FixedHost.AddThemeConstantOverride("separation", 6);
        column.AddChild(FixedHost);
        column.AddChild(ViewHost);
        margin.AddChild(column);
        background.AddChild(margin);
        AddChild(background);
    }

    /// <summary>The place and size now, to remember in the settings.</summary>
    public PanelWindowState Capture(bool detached) => new(detached, Position.X, Position.Y, Size.X, Size.Y);
}
