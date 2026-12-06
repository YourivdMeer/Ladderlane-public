using FactorySim.Core.Iec;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Scenes;

/// <summary>
/// The edge between a running program and the <see cref="TagStore"/>: the sensors go into the input variables before a scan, the
/// output variables go to the actuators after it. An Int output outside the range of its tag is clipped by the store; this class
/// notes which ones were, per scan, so a live view can show it. Every actuator is written on every scan: one without a variable
/// gets false or 0.
/// </summary>
public sealed class IoProcessImage : IPlcProcessImage
{
    private readonly TagStore _store;
    private readonly IReadOnlyList<IoVariable> _variables;
    private readonly List<(int Slot, int Index, bool Analog)> _inputs = new();
    private readonly List<(int Slot, int Index, bool Analog, TagDefinition Tag, string FullName)> _outputs = new();
    private readonly HashSet<string> _clipped = new(StringComparer.OrdinalIgnoreCase);

    /// <param name="slots">The slots of the bound program, see <see cref="PlcProgram.Slots"/>.</param>
    public IoProcessImage(TagStore store, IEnumerable<IoVariable> variables, IReadOnlyList<VariableSlot> slots)
    {
        _store = store;
        _variables = variables.ToArray();
        var slotOf = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
        foreach (VariableSlot slot in slots.Where(slot => slot.IsExternal))
        {
            slotOf.TryAdd(slot.FullName, slot.Index);
        }

        foreach (IoVariable variable in _variables)
        {
            if (variable.Error is not null || !slotOf.TryGetValue(variable.FullName, out int slot) || store.Find(variable.TagName) is not { } tag)
            {
                continue;
            }

            bool analog = tag.Kind == TagKind.Int;
            if (variable.IsInput)
            {
                int index = IndexIn(analog ? store.AnalogSensorNames : store.SensorNames, tag.Name);
                _inputs.Add((slot, index, analog));
            }
            else
            {
                int index = IndexIn(analog ? store.AnalogActuatorNames : store.ActuatorNames, tag.Name);
                _outputs.Add((slot, index, analog, tag, variable.FullName));
            }
        }
    }

    /// <summary>The variables this image was made with, in the order the scene gave them (also those that could not be used).</summary>
    public IReadOnlyList<IoVariable> Variables => _variables;

    /// <summary>The Int outputs that the last scan wrote outside the range of their tag (and so were clipped), by full name.</summary>
    public IReadOnlyCollection<string> Clipped => _clipped;

    public void ReadInputs(PlcValues values)
    {
        (bool[] bits, int[] numbers) = _store.SnapshotSensorImage();
        foreach ((int slot, int index, bool analog) in _inputs)
        {
            if (analog)
            {
                values.SetInteger(slot, numbers[index]);
            }
            else
            {
                values.SetBool(slot, bits[index]);
            }
        }
    }

    public void WriteOutputs(PlcValues values)
    {
        var bits = new bool[_store.ActuatorNames.Count];
        var numbers = new int[_store.AnalogActuatorNames.Count];
        _clipped.Clear();
        foreach ((int slot, int index, bool analog, TagDefinition tag, string fullName) in _outputs)
        {
            if (!analog)
            {
                bits[index] = values.GetBool(slot);
                continue;
            }

            long wanted = values.GetInteger(slot);
            int clipped = tag.Clip((int)Math.Clamp(wanted, int.MinValue, int.MaxValue));
            numbers[index] = clipped;
            if (clipped != wanted)
            {
                _clipped.Add(fullName);
            }
        }

        _store.ApplyActuatorImage(bits, numbers);
    }

    private static int IndexIn(IReadOnlyList<string> names, string name)
    {
        for (int i = 0; i < names.Count; i++)
        {
            if (names[i] == name)
            {
                return i;
            }
        }

        throw new InvalidOperationException($"Tag '{name}' is not in the store.");
    }
}
