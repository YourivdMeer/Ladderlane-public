using System.Globalization;
using FactorySim.Core.Iec;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Plc;

/// <summary>Where a variable of the live values comes from.</summary>
public enum LiveKind
{
    /// <summary>A variable of the program itself.</summary>
    Local,

    /// <summary>An I/O variable the PLC reads: a sensor of the scene.</summary>
    Input,

    /// <summary>An I/O variable the PLC writes: an actuator of the scene.</summary>
    Output,
}

/// <summary>
/// One line of the table <em>Live waarden</em>.
/// </summary>
/// <param name="Slot">The place of the variable in the running program.</param>
/// <param name="Name">The name as it is written in the code: <c>bRun</c>, or <c>IO.iStart</c> for an I/O variable.</param>
/// <param name="Value">The value now, in IEC notation.</param>
/// <param name="Pending">A value that was written and waits for the next scan, in IEC notation, or null.</param>
/// <param name="Tag">An I/O variable: the tag it stands for.</param>
/// <param name="TagValue">An I/O variable: the value the tag has in the simulation now (the forced one while it is forced), in IEC notation.</param>
/// <param name="Forced">An I/O variable: the tag is forced.</param>
/// <param name="Clipped">An INT output that the tag cut off at the end of its range.</param>
/// <param name="ClippedTo">When <see cref="Clipped"/>: the value the tag took instead, in IEC notation.</param>
public sealed record LiveRow(
    int Slot,
    string Name,
    IecType Type,
    LiveKind Kind,
    string Value,
    string? Pending,
    string? Tag,
    string? TagValue,
    bool Forced,
    bool Clipped,
    string? ClippedTo)
{
    /// <summary>True for an I/O variable (a variable of the scene).</summary>
    public bool IsIo => Kind != LiveKind.Local;

    /// <summary>True for a BOOL that is on, for the colour.</summary>
    public bool IsOn => Type.Kind == IecTypeKind.Bool && Value == "TRUE";
}

/// <summary>How a label after a declaration is coloured.</summary>
public enum LiveTone
{
    Neutral,
    On,
    Off,
}

/// <summary>The text after a line of the declaration: <c>= 42</c>, or <c>a = 1, b = 2</c> when one line declares more than one variable.</summary>
/// <param name="Text">The whole text.</param>
/// <param name="Tone">The colour of the whole label.</param>
/// <param name="Segments">Plan 67: a label of the body has pieces with a colour of their own (<c>bRun = </c>, then <c>TRUE</c> in green); the pieces make the text. Null for a label of one colour.</param>
public sealed record LiveLabel(string Text, LiveTone Tone, IReadOnlyList<LiveSegment>? Segments = null)
{
    /// <summary>Equal when text, colour and pieces are equal (a list has no value equality of its own), so a refresh without a change does not draw again.</summary>
    public bool Equals(LiveLabel? other) =>
        other is not null && Text == other.Text && Tone == other.Tone
        && (Segments is null ? other.Segments is null : other.Segments is not null && Segments.SequenceEqual(other.Segments));

    public override int GetHashCode() => HashCode.Combine(Text, Tone, Segments?.Count ?? 0);
}

/// <summary>
/// Plan 66: what the table <em>Live waarden</em> and the labels in the declaration show, without Godot. The values come from the program of the
/// link; for an I/O variable the tag comes from the tags of the simulation.
/// </summary>
public static partial class LiveValues
{
    /// <summary>The lines of the table: first the variables of the program, then the I/O variables, each in the order of the program.</summary>
    public static IReadOnlyList<LiveRow> Build(EmbeddedPlcLink link, IReadOnlyList<TagState> tags)
    {
        PlcProgram program = link.Program;
        var variables = new Dictionary<string, IoVariable>(StringComparer.OrdinalIgnoreCase);
        foreach (IoVariable variable in link.Variables)
        {
            variables.TryAdd(variable.FullName, variable);
        }

        var tagByName = new Dictionary<string, TagState>(StringComparer.Ordinal);
        foreach (TagState tag in tags)
        {
            tagByName[tag.Name] = tag;
        }

        var rows = new List<LiveRow>();
        foreach (bool external in new[] { false, true })
        {
            // The place of an instance of a function block (plan 76) has no value of its own; the variables of the instance are rows like any other.
            // Plan 78: a variable of a list of global variables is neither of the two; the table does not show it yet.
            foreach (VariableSlot slot in program.Slots.Where(s => s.IsExternal == external && !s.Type.IsPlaceholder && !s.FromList))
            {
                string value = IecLiteral.Format(slot.Type, program.ValueAt(slot.Index));
                string? pending = program.Pending.TryGetValue(slot.Index, out PlcValue waiting) ? IecLiteral.Format(slot.Type, waiting) : null;
                if (!external)
                {
                    rows.Add(new LiveRow(slot.Index, slot.Name, slot.Type, LiveKind.Local, value, pending, null, null, false, false, null));
                    continue;
                }

                variables.TryGetValue(slot.FullName, out IoVariable? io);
                tagByName.TryGetValue(io?.TagName ?? string.Empty, out TagState? tag);
                bool analog = tag is { Kind: TagKind.Int };
                string? tagValue = tag is null ? null : analog
                    ? tag.EffectiveNumber.ToString(CultureInfo.InvariantCulture)
                    : IecLiteral.Format(IecType.Bool, PlcValue.Of(tag.EffectiveValue));
                bool clipped = tag is not null && analog && !slot.IsInput && link.Clipped.Contains(slot.FullName);
                rows.Add(new LiveRow(
                    slot.Index, slot.FullName, slot.Type, slot.IsInput ? LiveKind.Input : LiveKind.Output, value, pending,
                    io?.TagName, tagValue, tag?.Forced ?? false, clipped, clipped ? tag!.Number.ToString(CultureInfo.InvariantCulture) : null));
            }
        }

        return rows;
    }

    /// <summary>The labels after the lines of the declaration, by line (0-based), for the variables of the program itself.</summary>
    public static IReadOnlyDictionary<int, LiveLabel> DeclarationLabels(PlcProgram program)
    {
        var perLine = new SortedDictionary<int, List<(string Name, string Value, IecType Type)>>();
        foreach (VariableSlot slot in program.Slots.Where(s => !s.IsExternal && !s.Type.IsPlaceholder && s.Origin is { Part: IecPart.Declaration }))
        {
            int line = slot.Origin!.Line - 1;
            if (line < 0)
            {
                continue;
            }

            if (!perLine.TryGetValue(line, out List<(string, string, IecType)>? list))
            {
                perLine[line] = list = new List<(string, string, IecType)>();
            }

            list.Add((slot.Name, IecLiteral.Format(slot.Type, program.ValueAt(slot.Index)), slot.Type));
        }

        var labels = new Dictionary<int, LiveLabel>();
        foreach ((int line, List<(string Name, string Value, IecType Type)> list) in perLine)
        {
            if (list.Count == 1)
            {
                (_, string value, IecType type) = list[0];
                LiveTone tone = type.Kind != IecTypeKind.Bool ? LiveTone.Neutral : value == "TRUE" ? LiveTone.On : LiveTone.Off;
                labels[line] = new LiveLabel("= " + value, tone);
            }
            else
            {
                labels[line] = new LiveLabel(string.Join(", ", list.Select(v => v.Name + " = " + v.Value)), LiveTone.Neutral);
            }
        }

        return labels;
    }
}
