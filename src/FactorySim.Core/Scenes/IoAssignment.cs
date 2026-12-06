using System.Globalization;
using System.Text.RegularExpressions;
using FactorySim.Core.Tags;

namespace FactorySim.Core.Scenes;

/// <summary>
/// Choosing the address of a tag (plan 43): pure functions on the list of tags of a scene. The area of a tag is not a choice:
/// it follows from the direction and the kind. A tag the user gives an address is an own address and goes before the automatic ones.
/// </summary>
public static partial class IoAssignment
{
    [GeneratedRegex(@"^%([IQ])([XW])(\d+)(?:\.(\d+))?$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex IecPattern();

    /// <summary>"coil", "discrete input", "holding register" or "input register".</summary>
    public static string AreaName(ModbusArea area) => area switch
    {
        ModbusArea.Coil => "coil",
        ModbusArea.DiscreteInput => "discrete input",
        ModbusArea.HoldingRegister => "holding register",
        _ => "input register",
    };

    /// <summary>
    /// Gives a tag the address in <paramref name="text"/>: a number (<c>11</c>) or an IEC address (<c>%IX1.3</c>, <c>%QW2</c>; case does
    /// not matter). A free address is taken. The address of an automatic tag is swapped: that tag gets the old address and stays
    /// automatic. The own address of another tag, a place outside the range, an address of the wrong direction or kind, and anything
    /// that is not an address are refused. The same address is no change. Empty goes back to automatic (<see cref="ResetAddress"/>).
    /// </summary>
    public static IoResult SetAddress(IReadOnlyList<TagMapEntry> tags, string tagName, string? text)
    {
        TagMapEntry? entry = tags.FirstOrDefault(tag => tag.Name == tagName);
        if (entry is null)
        {
            return Refused(tags, Strings.Or("io.address.unknown", "Er is geen tag {0}.", tagName));
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            return ResetAddress(tags, tagName);
        }

        (int offset, string? problem) = Parse(text.Trim(), entry);
        if (problem is not null)
        {
            return Refused(tags, problem);
        }

        int highest = TagMap.MaxOffset(entry.Area);
        if (offset < 0 || offset > highest)
        {
            return Refused(tags, Strings.Or("io.address.range", "{0} kan 0–{1} zijn.", Capital(AreaName(entry.Area)), highest));
        }

        if (offset == entry.Offset)
        {
            return new IoResult(tags, false, null, null);
        }

        TagMapEntry? other = tags.FirstOrDefault(tag => tag.Area == entry.Area && tag.Offset == offset && tag.Name != tagName);
        if (other?.OwnAddress == true)
        {
            return Refused(tags, Strings.Or("io.address.ownedby",
                "{0} {1} is het eigen adres van {2}. Zet dat eerst op een ander adres of op automatisch.",
                Capital(AreaName(entry.Area)), offset, other.Name));
        }

        TagMapEntry moved = entry with { Offset = offset, OwnAddress = true };
        moved = moved with { IecAddress = SceneTags.IecAddress(moved) };
        var changed = new List<TagMapEntry>();
        foreach (TagMapEntry tag in tags)
        {
            if (tag.Name == tagName)
            {
                changed.Add(moved);
            }
            else if (other is not null && tag.Name == other.Name)
            {
                TagMapEntry swapped = tag with { Offset = entry.Offset, OwnAddress = null };
                changed.Add(swapped with { IecAddress = SceneTags.IecAddress(swapped) });
            }
            else
            {
                changed.Add(tag);
            }
        }

        var lines = new List<string>();
        if (other is not null)
        {
            lines.Add(Strings.Or("io.address.swapped", "{0} staat nu op {1} {2}.", other.Name, AreaName(entry.Area), entry.Offset));
        }

        lines.AddRange(SizeWarnings(changed));
        return new IoResult(Ordered(changed), true, lines.Count == 0 ? null : string.Join(" ", lines), null);
    }

    /// <summary>
    /// Back to automatic: the tag takes the lowest free place in its area and is no longer an own address. Nothing changes for a tag
    /// that is automatic already.
    /// </summary>
    public static IoResult ResetAddress(IReadOnlyList<TagMapEntry> tags, string tagName)
    {
        TagMapEntry? entry = tags.FirstOrDefault(tag => tag.Name == tagName);
        if (entry is null)
        {
            return Refused(tags, Strings.Or("io.address.unknown", "Er is geen tag {0}.", tagName));
        }

        if (entry.OwnAddress != true)
        {
            return new IoResult(tags, false, null, null);
        }

        var used = tags.Where(tag => tag.Area == entry.Area && tag.Name != tagName).Select(tag => tag.Offset).ToHashSet();
        int offset = 0;
        while (used.Contains(offset))
        {
            offset++;
        }

        TagMapEntry back = entry with { Offset = offset, OwnAddress = null };
        back = back with { IecAddress = SceneTags.IecAddress(back) };
        return new IoResult(Ordered(tags.Select(tag => tag.Name == tagName ? back : tag)), true, null, null);
    }

    /// <summary>
    /// Gives a tag the name of its PLC variable (plan 43). The list name <c>IO.</c> is fixed: type the rest, with or without
    /// <c>IO.</c>. It must be an IEC identifier (a letter or <c>_</c>, then letters, digits and <c>_</c>; no <c>__</c>, not ending in
    /// <c>_</c>, at most 60 characters), no reserved word of Structured Text, and different from every other variable whatever the
    /// case, since ST does not tell them apart. Empty goes back to the name made from the tag name.
    /// </summary>
    public static IoResult SetVariable(IReadOnlyList<TagMapEntry> tags, string tagName, string? text)
    {
        TagMapEntry? entry = tags.FirstOrDefault(tag => tag.Name == tagName);
        if (entry is null)
        {
            return Refused(tags, Strings.Or("io.address.unknown", "Er is geen tag {0}.", tagName));
        }

        string chosen;
        bool own;
        if (string.IsNullOrWhiteSpace(text))
        {
            var taken = tags.Where(tag => tag.Name != tagName && !string.IsNullOrWhiteSpace(tag.Variable))
                .Select(tag => tag.Variable!).ToHashSet(StringComparer.OrdinalIgnoreCase);
            string derived = SceneTags.VariableName(entry.Direction, entry.Name);
            chosen = derived;
            for (int number = 2; taken.Contains(chosen); number++)
            {
                chosen = derived + number.ToString(CultureInfo.InvariantCulture);
            }

            own = false;
            if (entry.OwnVariable != true && string.Equals(entry.Variable, chosen, StringComparison.OrdinalIgnoreCase))
            {
                return new IoResult(tags, false, null, null);
            }
        }
        else
        {
            string typed = text.Trim();
            string name = typed.StartsWith("IO.", StringComparison.OrdinalIgnoreCase) ? typed[3..] : typed;
            string? problem = VariableProblem(name);
            if (problem is not null)
            {
                return Refused(tags, problem);
            }

            chosen = "IO." + name;
            if (chosen == entry.Variable)
            {
                return new IoResult(tags, false, null, null);
            }

            TagMapEntry? other = tags.FirstOrDefault(tag => tag.Name != tagName
                && string.Equals(tag.Variable, chosen, StringComparison.OrdinalIgnoreCase));
            if (other is not null)
            {
                return Refused(tags, Strings.Or("io.variable.taken", "{0} is al de naam van {1}.", chosen, other.Name));
            }

            own = true;
        }

        TagMapEntry updated = entry with { Variable = chosen, OwnVariable = own ? true : null };
        return new IoResult(tags.Select(tag => tag.Name == tagName ? updated : tag).ToArray(), true, null, null);
    }

    private static readonly HashSet<string> ReservedWords = new(
        new[] { "IF", "THEN", "ELSE", "ELSIF", "END_IF", "CASE", "OF", "END_CASE", "FOR", "TO", "BY", "DO", "END_FOR", "WHILE", "END_WHILE", "REPEAT", "UNTIL", "END_REPEAT", "EXIT", "RETURN", "CONTINUE", "AND", "OR", "XOR", "NOT", "MOD", "TRUE", "FALSE", "VAR", "VAR_INPUT", "VAR_OUTPUT", "VAR_IN_OUT", "VAR_GLOBAL", "VAR_EXTERNAL", "VAR_TEMP", "VAR_STAT", "VAR_CONFIG", "END_VAR", "PROGRAM", "END_PROGRAM", "FUNCTION", "END_FUNCTION", "FUNCTION_BLOCK", "END_FUNCTION_BLOCK", "TYPE", "END_TYPE", "STRUCT", "END_STRUCT", "ARRAY", "BOOL", "BYTE", "WORD", "DWORD", "LWORD", "SINT", "INT", "DINT", "LINT", "USINT", "UINT", "UDINT", "ULINT", "REAL", "LREAL", "STRING", "WSTRING", "CHAR", "WCHAR", "TIME", "LTIME", "DATE", "TOD", "DT", "LDT", "LTOD", "CONSTANT", "RETAIN", "NON_RETAIN", "PERSISTENT", "AT", "ACTION", "END_ACTION", "STEP", "END_STEP", "INITIAL_STEP", "TRANSITION", "END_TRANSITION", "FROM", "METHOD", "END_METHOD", "INTERFACE", "END_INTERFACE", "EXTENDS", "IMPLEMENTS", "THIS", "SUPER", "PROPERTY", "END_PROPERTY", "NAMESPACE", "END_NAMESPACE", "ADR", "SIZEOF", "REF", "REFERENCE", "POINTER", "NULL", "ANY", "ANY_INT", "ANY_REAL", "ANY_NUM", "ANY_BIT", "ANY_STRING", "ANY_DATE", "ANY_DERIVED", "ANY_ELEMENTARY", "CONFIGURATION", "END_CONFIGURATION", "RESOURCE", "END_RESOURCE", "TASK", "WITH", "ON", "READ_ONLY", "READ_WRITE", "R_EDGE", "F_EDGE", "IO" }, StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Why a name is no PLC variable (with or without <c>IO.</c>): not an identifier, too long, or a reserved word; null when it is fine.
    /// </summary>
    public static string? VariableProblem(string? text)
    {
        string name = text?.Trim() ?? string.Empty;
        if (name.StartsWith("IO.", StringComparison.OrdinalIgnoreCase))
        {
            name = name[3..];
        }

        if (name.Length is 0 or > 60 || !(char.IsAsciiLetter(name[0]) || name[0] == '_')
            || !name.All(c => char.IsAsciiLetterOrDigit(c) || c == '_') || name.Contains("__") || name.EndsWith('_'))
        {
            return Strings.Or("io.variable.invalid",
                "Geen geldige naam. Gebruik letters, cijfers en _, begin met een letter of _, zonder __ en niet eindigend op _ (hoogstens 60 tekens).");
        }

        return ReservedWords.Contains(name)
            ? Strings.Or("io.variable.reserved", "{0} is een gereserveerd woord in Structured Text.", name)
            : null;
    }

    /// <summary>The areas that hold more than <paramref name="size"/> addresses (the highest offset + 1), for the warning and the test PLC.</summary>
    public static IReadOnlyList<(ModbusArea Area, int Count)> Oversized(IEnumerable<TagMapEntry> tags, int size = TagMap.WarnAbove + 1) =>
        tags.GroupBy(tag => tag.Area)
            .Select(group => (Area: group.Key, Count: group.Max(tag => tag.Offset) + 1))
            .Where(area => area.Count > size)
            .OrderBy(area => area.Area)
            .ToArray();

    private static IEnumerable<string> SizeWarnings(IEnumerable<TagMapEntry> tags) =>
        Oversized(tags).Select(area => Strings.Or("io.address.size",
            "Let op: {0} gaat tot {1}. De ingebouwde test-PLC en de fake-PLC hebben {2} adressen per gebied.",
            AreaName(area.Area), area.Count - 1, TagMap.WarnAbove + 1));

    private static IoResult Refused(IReadOnlyList<TagMapEntry> tags, string error) => new(tags, false, null, error);

    private static IReadOnlyList<TagMapEntry> Ordered(IEnumerable<TagMapEntry> tags) =>
        tags.OrderBy(tag => tag.Direction).ThenBy(tag => tag.Area).ThenBy(tag => tag.Offset).ToArray();

    private static string Capital(string text) => char.ToUpperInvariant(text[0]) + text[1..];

    /// <summary>The offset in a typed address, or the reason it is not one for this tag.</summary>
    private static (int Offset, string? Problem) Parse(string text, TagMapEntry entry)
    {
        string invalid = Strings.Or("io.address.invalid", "Geen adres. Typ een nummer (11) of een IEC-adres (%IX1.3).");
        if (text.All(char.IsAsciiDigit))
        {
            return int.TryParse(text, NumberStyles.None, CultureInfo.InvariantCulture, out int plain) ? (plain, null) : (0, invalid);
        }

        Match match = IecPattern().Match(text);
        if (!match.Success)
        {
            return (0, invalid);
        }

        bool sensor = char.ToUpperInvariant(match.Groups[1].Value[0]) == 'I';
        bool word = char.ToUpperInvariant(match.Groups[2].Value[0]) == 'W';
        bool hasBit = match.Groups[4].Success;
        if (!int.TryParse(match.Groups[3].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
            || word == hasBit)
        {
            return (0, invalid);
        }

        int offset = number;
        if (!word)
        {
            if (!int.TryParse(match.Groups[4].Value, NumberStyles.None, CultureInfo.InvariantCulture, out int bit) || bit > 7)
            {
                return (0, invalid);
            }

            offset = number * 8 + bit;
        }

        if (sensor != (entry.Direction == TagDirection.Sensor))
        {
            return (0, entry.Direction == TagDirection.Sensor
                ? Strings.Or("io.address.kind.sensor", "Een sensor hoort op een ingang van de PLC (%IX… of %IW…).")
                : Strings.Or("io.address.kind.actuator", "Een actuator hoort op een uitgang van de PLC (%QX… of %QW…)."));
        }

        if (word != entry.IsAnalog)
        {
            return (0, entry.IsAnalog
                ? Strings.Or("io.address.kind.word", "Een getal-tag hoort op een woord (%IW3, %QW2).")
                : Strings.Or("io.address.kind.bit", "Een bit-tag hoort op een bit (%IX1.3, %QX0.5)."));
        }

        return (offset, null);
    }
}
