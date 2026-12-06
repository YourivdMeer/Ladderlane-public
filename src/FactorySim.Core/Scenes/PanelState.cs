namespace FactorySim.Core.Scenes;

/// <summary>What one sensor element of the panel gives the PLC right now.</summary>
/// <param name="Value">Bool elements: the signal.</param>
/// <param name="Number">Knobs: the number 0 to 1000.</param>
public sealed record PanelSignal(string Name, bool IsAnalog, bool Value, int Number);

/// <summary>
/// The state of the controls of an operator panel while the simulation runs, with the same behaviour as the 3D
/// parts: <see cref="ButtonLogic"/> for push buttons, switches and emergency stops, <see cref="KnobLogic"/> for knobs.
/// Build a new one when the scene changes.
/// </summary>
public sealed class PanelState
{
    private readonly List<PanelElement> _elements;
    private readonly Dictionary<string, ButtonLogic> _buttons = new(StringComparer.Ordinal);
    private readonly Dictionary<string, KnobLogic> _knobs = new(StringComparer.Ordinal);

    public PanelState(ScenePanel panel)
    {
        _elements = panel.Elements.ToList();
        foreach (PanelElement element in _elements)
        {
            switch (element.Kind)
            {
                case PanelElementKind.Button:
                    _buttons[element.Id] = new ButtonLogic(latching: false, normallyClosed: false);
                    break;
                case PanelElementKind.Switch:
                    _buttons[element.Id] = new ButtonLogic(latching: true, normallyClosed: false);
                    break;
                case PanelElementKind.Estop:
                    _buttons[element.Id] = new ButtonLogic(latching: true, normallyClosed: true);
                    break;
                case PanelElementKind.Knob:
                    _knobs[element.Id] = new KnobLogic(element.Start);
                    break;
            }
        }
    }

    /// <summary>Presses a push button, switch or emergency stop; other ids do nothing.</summary>
    public void Press(string id)
    {
        if (_buttons.TryGetValue(id, out ButtonLogic? button))
        {
            button.Press();
        }
    }

    public void Release(string id)
    {
        if (_buttons.TryGetValue(id, out ButtonLogic? button))
        {
            button.Release();
        }
    }

    /// <summary>Turns a knob by a number of steps of <see cref="KnobLogic.StepSize"/>.</summary>
    public void Turn(string id, int steps)
    {
        if (_knobs.TryGetValue(id, out KnobLogic? knob))
        {
            knob.Step(steps);
        }
    }

    /// <summary>Sets a knob to a value (clipped to 0 to 1000), for dragging.</summary>
    public void SetKnob(string id, int value)
    {
        if (_knobs.TryGetValue(id, out KnobLogic? knob))
        {
            knob.Set(value);
        }
    }

    /// <summary>True while a push button is held, a switch is on, or an emergency stop is pushed in.</summary>
    public bool Engaged(string id) => _buttons.TryGetValue(id, out ButtonLogic? button) && button.Engaged;

    /// <summary>The value of a knob; 0 for an id that is no knob.</summary>
    public int KnobValue(string id) => _knobs.TryGetValue(id, out KnobLogic? knob) ? knob.Value : 0;

    /// <summary>The sensor elements with what they give the PLC, in panel order.</summary>
    public IEnumerable<PanelSignal> SensorValues()
    {
        foreach (PanelElement element in _elements)
        {
            if (_buttons.TryGetValue(element.Id, out ButtonLogic? button))
            {
                yield return new PanelSignal(element.Name, false, button.Signal, 0);
            }
            else if (_knobs.TryGetValue(element.Id, out KnobLogic? knob))
            {
                yield return new PanelSignal(element.Name, true, false, knob.Value);
            }
        }
    }

    /// <summary>Buttons released, switches off, emergency stops not pushed in, knobs back on their start value.</summary>
    public void Reset()
    {
        foreach (ButtonLogic button in _buttons.Values)
        {
            button.Reset();
        }

        foreach (KnobLogic knob in _knobs.Values)
        {
            knob.Reset();
        }
    }
}
