using FactorySim.Core.Scenes;

namespace FactorySim.Core.Tests;

/// <summary>Plan 42: the behaviour of the operator panel controls.</summary>
public class PanelStateTests
{
    private static readonly AssetCatalog Catalog =
        AssetCatalog.FromJson(File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "catalog.json")));

    private static (Scene Scene, Dictionary<PanelElementKind, PanelElement> Elements) Panel()
    {
        var scene = new Scene();
        Assert.Null(scene.SetPanelFixed(false, Catalog));
        var elements = new Dictionary<PanelElementKind, PanelElement>();
        foreach (PanelElementKind kind in Enum.GetValues<PanelElementKind>())
        {
            Assert.Null(scene.AddPanelElement(0, 99, kind, Catalog, out PanelElement? added));
            elements[kind] = added!;
        }

        Assert.Null(scene.SetPanelElementStart(elements[PanelElementKind.Knob].Id, 500, Catalog));
        elements[PanelElementKind.Knob] = scene.Panel.Find(elements[PanelElementKind.Knob].Id)!;
        return (scene, elements);
    }

    private static PanelSignal Signal(PanelState state, PanelElement element) => state.SensorValues().Single(s => s.Name == element.Name);

    [Fact]
    public void A_push_button_is_true_only_while_held()
    {
        (Scene scene, var e) = Panel();
        var state = new PanelState(scene.Panel);
        PanelElement button = e[PanelElementKind.Button];

        Assert.False(Signal(state, button).Value);
        state.Press(button.Id);
        Assert.True(Signal(state, button).Value);
        state.Release(button.Id);
        Assert.False(Signal(state, button).Value);
    }

    [Fact]
    public void A_switch_changes_over_per_click()
    {
        (Scene scene, var e) = Panel();
        var state = new PanelState(scene.Panel);
        PanelElement sw = e[PanelElementKind.Switch];

        state.Press(sw.Id);
        state.Release(sw.Id);
        Assert.True(Signal(state, sw).Value);
        state.Press(sw.Id);
        state.Release(sw.Id);
        Assert.False(Signal(state, sw).Value);
    }

    [Fact]
    public void An_emergency_stop_is_true_until_pushed_in_and_stays_false_until_the_next_click()
    {
        (Scene scene, var e) = Panel();
        var state = new PanelState(scene.Panel);
        PanelElement stop = e[PanelElementKind.Estop];

        Assert.True(Signal(state, stop).Value);
        state.Press(stop.Id);
        state.Release(stop.Id);
        Assert.False(Signal(state, stop).Value);
        state.Press(stop.Id);
        state.Release(stop.Id);
        Assert.True(Signal(state, stop).Value);
    }

    [Fact]
    public void A_knob_turns_by_fifty_within_zero_and_a_thousand_and_starts_on_its_start_value()
    {
        (Scene scene, var e) = Panel();
        var state = new PanelState(scene.Panel);
        PanelElement knob = e[PanelElementKind.Knob];

        Assert.Equal(500, Signal(state, knob).Number);
        state.Turn(knob.Id, 3);
        Assert.Equal(650, Signal(state, knob).Number);
        state.Turn(knob.Id, 100);
        Assert.Equal(KnobLogic.Maximum, Signal(state, knob).Number);
        state.Turn(knob.Id, -100);
        Assert.Equal(0, Signal(state, knob).Number);
        Assert.True(Signal(state, knob).IsAnalog);
    }

    [Fact]
    public void Only_the_sensor_elements_give_a_signal()
    {
        (Scene scene, var e) = Panel();
        var state = new PanelState(scene.Panel);

        Assert.Equal(4, state.SensorValues().Count());
        Assert.DoesNotContain(state.SensorValues(), s => s.Name == e[PanelElementKind.Lamp].Name);
        Assert.DoesNotContain(state.SensorValues(), s => s.Name == e[PanelElementKind.Display].Name);
    }

    [Fact]
    public void Reset_releases_everything()
    {
        (Scene scene, var e) = Panel();
        var state = new PanelState(scene.Panel);
        state.Press(e[PanelElementKind.Button].Id);
        state.Press(e[PanelElementKind.Switch].Id);
        state.Press(e[PanelElementKind.Estop].Id);
        state.Turn(e[PanelElementKind.Knob].Id, 5);

        state.Reset();

        Assert.False(Signal(state, e[PanelElementKind.Button]).Value);
        Assert.False(Signal(state, e[PanelElementKind.Switch]).Value);
        Assert.True(Signal(state, e[PanelElementKind.Estop]).Value);
        Assert.Equal(500, Signal(state, e[PanelElementKind.Knob]).Number);
    }

    [Fact]
    public void An_unknown_id_does_nothing()
    {
        (Scene scene, _) = Panel();
        var state = new PanelState(scene.Panel);

        state.Press("nope");
        state.Turn("nope", 1);

        Assert.Equal(0, state.KnobValue("nope"));
        Assert.False(state.Engaged("nope"));
    }
}
