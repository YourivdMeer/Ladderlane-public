using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Plc.TestPlc;

/// <summary>
/// Whether a tag map fits the <see cref="SorterProgram"/> (plan 34): the seven sensors and four actuators of the
/// MVP scene, each by name (case does not matter) on the address the sorter reads or writes. Extra tags are fine.
/// </summary>
public sealed record TestPlcFit(IReadOnlyList<string> Problems)
{
    private static readonly (string Name, ModbusArea Area, int Offset)[] Required =
    {
        ("Start button", ModbusArea.Coil, SorterProgram.StartCoil),
        ("Stop button", ModbusArea.Coil, SorterProgram.StopCoil),
        ("At pusher", ModbusArea.Coil, SorterProgram.AtPusherCoil),
        ("High box", ModbusArea.Coil, SorterProgram.HighBoxCoil),
        ("Pusher back", ModbusArea.Coil, SorterProgram.PusherBackCoil),
        ("Pusher front", ModbusArea.Coil, SorterProgram.PusherFrontCoil),
        ("Sim running", ModbusArea.Coil, SorterProgram.SimRunningCoil),
        ("Conveyor", ModbusArea.DiscreteInput, SorterProgram.ConveyorOutput),
        ("Pusher", ModbusArea.DiscreteInput, SorterProgram.PusherOutput),
        ("Emitter", ModbusArea.DiscreteInput, SorterProgram.EmitterOutput),
        ("Run lamp", ModbusArea.DiscreteInput, SorterProgram.RunLampOutput),
    };

    /// <summary>True when nothing is missing or misplaced.</summary>
    public bool Fits => Problems.Count == 0;

    /// <summary>One Dutch sentence for a tooltip; empty when the map fits.</summary>
    public string Reason => Fits
        ? string.Empty
        : Strings.Or("testplc.fit.intro", "De test-PLC past alleen bij de MVP-scène (sorteren op hoogte). Deze scène wijkt af: ")
            + string.Join("; ", Problems.Take(4))
            + (Problems.Count > 4 ? Strings.Or("testplc.fit.more", "; en nog {0}", Problems.Count - 4) : string.Empty) + ".";

    public static TestPlcFit Check(IEnumerable<TagMapEntry> entries)
    {
        var list = entries.ToArray();
        var problems = new List<string>();
        foreach ((string name, ModbusArea area, int offset) in Required)
        {
            TagMapEntry? entry = list.FirstOrDefault(e => string.Equals(e.Name, name, StringComparison.OrdinalIgnoreCase));
            if (entry is null)
            {
                problems.Add(Strings.Or("testplc.fit.missing", "mist {0}", name));
            }
            else if (entry.Area != area || entry.Offset != offset)
            {
                problems.Add(Strings.Or("testplc.fit.moved", "{0} staat op {1} {2} in plaats van {3} {4}", name, Short(entry.Area), entry.Offset, Short(area), offset));
            }
        }

        // The test PLC has a fixed number of addresses per area; a scene that reaches further would drop the connection (plan 43).
        foreach ((ModbusArea area, int count) in IoAssignment.Oversized(list, TestPlcServer.DefaultSize))
        {
            problems.Add(Strings.Or("testplc.fit.size", "{0} gaat tot {1}; de test-PLC heeft {2} adressen per gebied",
                Short(area), count - 1, TestPlcServer.DefaultSize));
        }

        // A belt with a speed tag stands still for this program: it writes no input registers (plan 40).
        if (list.Any(entry => string.Equals(entry.Name, "Conveyor speed", StringComparison.OrdinalIgnoreCase)))
        {
            problems.Add(Strings.Or("testplc.fit.speed", "{0} heeft Snelheid via PLC; de test-PLC schrijft geen snelheid", "Conveyor"));
        }

        return new TestPlcFit(problems);
    }

    private static string Short(ModbusArea area) => area switch
    {
        ModbusArea.Coil => "coil",
        ModbusArea.DiscreteInput => "discrete input",
        ModbusArea.HoldingRegister => "holding register",
        _ => "input register",
    };
}
