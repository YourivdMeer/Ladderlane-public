using System;
using System.Collections.Generic;
using System.Globalization;
using FactorySim.Core;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using Godot;

namespace FactorySim.App.Ui;

/// <summary>
/// Plan 42: the operator panel of a scene, one row of controls per row of the panel. The same control shows in the
/// strip under the toolbar and in the detached window; clicks go to a <see cref="PanelState"/>, lamps and displays
/// follow the tags.
/// </summary>
public partial class PanelView : VBoxContainer
{
    private static readonly Color Dim = new(0.30f, 0.32f, 0.36f);

    private readonly Dictionary<string, Action<TagState>> _fromTags = new(StringComparer.Ordinal);
    private readonly List<Action> _fromState = new();
    private readonly Dictionary<string, Control> _widgets = new(StringComparer.Ordinal);
    private PanelState _state = new(new ScenePanel());

    /// <summary>The element widgets by element id, for the self-test.</summary>
    public IReadOnlyDictionary<string, Control> Widgets => _widgets;

    /// <summary>How many rows are drawn.</summary>
    public int RowCount { get; private set; }

    public override void _Ready()
    {
        ProcessMode = ProcessModeEnum.Always;
        AddThemeConstantOverride("separation", 4);
    }

    /// <summary>Draws the panel again for a scene, with the state that its controls act on.</summary>
    public void Rebuild(ScenePanel panel, PanelState state)
    {
        _state = state;
        _fromTags.Clear();
        _fromState.Clear();
        _widgets.Clear();
        foreach (Node child in GetChildren())
        {
            RemoveChild(child);
            child.QueueFree();
        }

        RowCount = 0;
        foreach (IReadOnlyList<PanelElement> row in panel.Rows)
        {
            if (row.Count == 0)
            {
                continue;
            }

            var line = new HBoxContainer();
            line.AddThemeConstantOverride("separation", 8);
            foreach (PanelElement element in row)
            {
                Control widget = Make(element);
                _widgets[element.Id] = widget;
                line.AddChild(widget);
            }

            AddChild(line);
            RowCount++;
        }
    }

    /// <summary>Lets the lamps and displays follow the tags.</summary>
    public void Refresh(IReadOnlyList<TagState> tags)
    {
        if (_fromTags.Count == 0)
        {
            return;
        }

        foreach (TagState tag in tags)
        {
            if (_fromTags.TryGetValue(tag.Name, out Action<TagState>? update))
            {
                update(tag);
            }
        }
    }

    /// <summary>The text that a display element shows now, for the self-test.</summary>
    public string DisplayValue(string id) =>
        _widgets.TryGetValue(id, out Control? box) && box.GetChildCount() > 1 && box.GetChild(1) is Label label ? label.Text : string.Empty;

    /// <summary>The colour of a lamp element now, for the self-test.</summary>
    public Color? LampColor(string id) =>
        _widgets.TryGetValue(id, out Control? box) && box.GetChildCount() > 0 && box.GetChild(0) is ColorRect rect ? rect.Color : null;

    public override void _Process(double delta)
    {
        // The look of buttons and knobs follows the state, so a reset or a latching click shows at once.
        foreach (Action update in _fromState)
        {
            update();
        }
    }

    private Control Make(PanelElement element) => element.Kind switch
    {
        PanelElementKind.Button or PanelElementKind.Switch or PanelElementKind.Estop => MakeButton(element),
        PanelElementKind.Lamp => MakeLamp(element),
        PanelElementKind.Knob => MakeKnob(element),
        _ => MakeDisplay(element),
    };

    private Control MakeButton(PanelElement element)
    {
        Color colour = ColourOf(element.EffectiveColor);
        var button = new Button
        {
            Text = element.DisplayLabel,
            FocusMode = FocusModeEnum.None,
            TooltipText = element.Name,
            CustomMinimumSize = new Vector2(64.0f, 28.0f),
        };
        string id = element.Id;
        button.ButtonDown += () => _state.Press(id);
        button.ButtonUp += () => _state.Release(id);
        button.Modulate = Tint(colour, false);
        _fromState.Add(() => button.Modulate = Tint(colour, _state.Engaged(id)));
        return button;
    }

    private Control MakeLamp(PanelElement element)
    {
        Color colour = ColourOf(element.EffectiveColor);
        var box = new HBoxContainer { TooltipText = element.Name };
        var lamp = new ColorRect
        {
            CustomMinimumSize = new Vector2(20.0f, 20.0f),
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
            Color = Dim,
        };
        box.AddChild(lamp);
        box.AddChild(new Label { Text = element.DisplayLabel });
        _fromTags[element.Name] = tag => lamp.Color = tag.EffectiveValue ? colour : Dim;
        return box;
    }

    private Control MakeKnob(PanelElement element)
    {
        var box = new HBoxContainer { TooltipText = element.Name };
        box.AddChild(new Label { Text = element.DisplayLabel });
        var slider = new HSlider
        {
            MinValue = 0,
            MaxValue = KnobLogic.Maximum,
            Step = KnobLogic.StepSize,
            Value = _state.KnobValue(element.Id),
            CustomMinimumSize = new Vector2(110.0f, 24.0f),
            FocusMode = FocusModeEnum.None,
            SizeFlagsVertical = SizeFlags.ShrinkCenter,
        };
        var value = new Label { Text = _state.KnobValue(element.Id).ToString(CultureInfo.InvariantCulture) };
        string id = element.Id;
        slider.ValueChanged += v => _state.SetKnob(id, (int)Math.Round(v));
        box.AddChild(slider);
        box.AddChild(value);
        _fromState.Add(() =>
        {
            int now = _state.KnobValue(id);
            if ((int)Math.Round(slider.Value) != now)
            {
                slider.SetValueNoSignal(now);
            }

            value.Text = now.ToString(CultureInfo.InvariantCulture);
        });
        return box;
    }

    private Control MakeDisplay(PanelElement element)
    {
        var box = new HBoxContainer { TooltipText = element.Name };
        box.AddChild(new Label { Text = element.DisplayLabel });
        var text = new Label
        {
            Text = DisplayText.Format(0, element.Decimals),
            CustomMinimumSize = new Vector2(64.0f, 0.0f),
            HorizontalAlignment = HorizontalAlignment.Right,
            Modulate = Shell.Good,
        };
        box.AddChild(text);
        int decimals = element.Decimals;
        _fromTags[element.Name] = tag => text.Text = DisplayText.Format(tag.EffectiveNumber, decimals);
        return box;
    }

    private static Color Tint(Color colour, bool engaged) => engaged ? colour.Lightened(0.35f) : colour.Darkened(0.35f);

    private static Color ColourOf(string name) => name switch
    {
        PanelColors.Red => new Color(0.90f, 0.22f, 0.20f),
        PanelColors.Yellow => new Color(0.95f, 0.80f, 0.20f),
        PanelColors.Blue => new Color(0.30f, 0.55f, 0.95f),
        PanelColors.White => new Color(0.92f, 0.92f, 0.92f),
        _ => new Color(0.30f, 0.80f, 0.35f),
    };
}
