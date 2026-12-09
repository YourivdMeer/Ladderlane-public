using FactorySim.Core.Iec;

namespace FactorySim.Core.Plc;

/// <summary>Plan 67: the labels behind the lines of the body.</summary>
public static partial class LiveValues
{
    /// <summary>
    /// The labels behind the lines of the body, by line (0-based, as the editor counts), from the names per line that
    /// <see cref="StWatch.VariablesPerLine(string, string?)"/> found (1-based). A name is looked up the way the binder does it: a variable of
    /// the program first, then a bare name of an I/O variable (<c>iStart</c> for <c>IO.iStart</c>) when only one has it, then the full name. The
    /// label shows the name as it is written in the code and the value in IEC notation: <c>bRun = TRUE, nStep = 10</c>; the <c>TRUE</c> and
    /// <c>FALSE</c> have a colour of their own (<see cref="LiveLabel.Segments"/>). A name that is no variable is left out, and so is a line with no
    /// variable. The same variable twice on a line is shown once.
    /// </summary>
    public static IReadOnlyDictionary<int, LiveLabel> BodyLabels(PlcProgram program, IReadOnlyDictionary<int, IReadOnlyList<string>> watch)
    {
        var labels = new Dictionary<int, LiveLabel>();
        if (watch.Count == 0)
        {
            return labels;
        }

        var locals = new Dictionary<string, VariableSlot>(StringComparer.OrdinalIgnoreCase);
        var externalsByFull = new Dictionary<string, VariableSlot>(StringComparer.OrdinalIgnoreCase);
        var externalsByBare = new Dictionary<string, List<VariableSlot>>(StringComparer.OrdinalIgnoreCase);
        foreach (VariableSlot slot in program.Slots)
        {
            if (!slot.IsExternal)
            {
                if (!slot.Type.IsPlaceholder)
                {
                    locals.TryAdd(slot.FullName, slot);       // the place of an instance (plan 76) has no value to show
                }

                continue;
            }

            externalsByFull.TryAdd(slot.FullName, slot);
            if (!externalsByBare.TryGetValue(slot.Name, out List<VariableSlot>? same))
            {
                externalsByBare[slot.Name] = same = new List<VariableSlot>();
            }

            same.Add(slot);
        }

        foreach ((int line, IReadOnlyList<string> names) in watch)
        {
            var shown = new HashSet<int>();
            var parts = new List<LiveSegment>();
            foreach (string name in names)
            {
                VariableSlot? slot = Find(name, locals, externalsByFull, externalsByBare);
                if (slot is null || !shown.Add(slot.Index))
                {
                    continue;
                }

                string value = IecLiteral.Format(slot.Type, program.ValueAt(slot.Index));
                LiveTone tone = slot.Type.Kind != IecTypeKind.Bool ? LiveTone.Neutral : value == "TRUE" ? LiveTone.On : LiveTone.Off;
                if (parts.Count > 0)
                {
                    parts.Add(new LiveSegment(", ", LiveTone.Neutral));
                }

                parts.Add(new LiveSegment(name + " = ", LiveTone.Neutral));
                parts.Add(new LiveSegment(value, tone));
            }

            if (parts.Count > 0)
            {
                // One variable that is a BOOL colours the whole label, like a label of the declaration; more variables colour their own value only.
                LiveTone whole = parts.Count == 2 ? parts[1].Tone : LiveTone.Neutral;
                labels[line - 1] = new LiveLabel(string.Concat(parts.Select(p => p.Text)), whole, parts);
            }
        }

        return labels;
    }

    private static VariableSlot? Find(
        string name,
        Dictionary<string, VariableSlot> locals,
        Dictionary<string, VariableSlot> externalsByFull,
        Dictionary<string, List<VariableSlot>> externalsByBare)
    {
        if (locals.TryGetValue(name, out VariableSlot? local))
        {
            return local;
        }

        if (!name.Contains('.', StringComparison.Ordinal) && externalsByBare.TryGetValue(name, out List<VariableSlot>? same) && same.Count == 1)
        {
            return same[0];
        }

        return externalsByFull.GetValueOrDefault(name);
    }
}
