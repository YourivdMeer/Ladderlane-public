using System.Collections.Generic;
using FactorySim.Core.Iec;
using Godot;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 62: a thin <see cref="SyntaxHighlighter"/> over <see cref="StHighlight"/>. The pieces are worked out once per
/// change of the text (<see cref="Refresh"/>), not per line, so a comment that opens on an earlier line colours the lines
/// below it. The lines and columns of Core are 1-based; Godot's are 0-based.
/// </summary>
public partial class StHighlighter : SyntaxHighlighter
{
    private Dictionary<int, List<StHighlightSpan>> _byLine = new();

    /// <summary>How many times Godot asked for a line (for the self-test).</summary>
    public int Calls { get; private set; }

    /// <summary>Works out the pieces of this text and makes Godot ask for every line again.</summary>
    public void Refresh(string text)
    {
        var byLine = new Dictionary<int, List<StHighlightSpan>>();
        foreach (StHighlightSpan span in StHighlight.Spans(text))
        {
            if (!byLine.TryGetValue(span.Line - 1, out List<StHighlightSpan>? list))
            {
                byLine[span.Line - 1] = list = new List<StHighlightSpan>();
            }

            list.Add(span);
        }

        _byLine = byLine;
        ClearHighlightingCache();
    }

    public override Godot.Collections.Dictionary _GetLineSyntaxHighlighting(int line)
    {
        Calls++;
        var result = new Godot.Collections.Dictionary();
        if (!_byLine.TryGetValue(line, out List<StHighlightSpan>? spans))
        {
            return result;
        }

        // Each key is the column where a colour starts; it lasts until the next key, so after a piece the normal colour is set again.
        int next = 0;
        foreach (StHighlightSpan span in spans)
        {
            int column = span.Column - 1;
            if (column > next)
            {
                result[next] = Entry(StPalette.Text);
            }

            result[column] = Entry(StPalette.Of(span.Kind));
            next = column + span.Length;
        }

        result[next] = Entry(StPalette.Text);
        return result;
    }

    private static Godot.Collections.Dictionary Entry(Color color) => new() { { "color", color } };
}
