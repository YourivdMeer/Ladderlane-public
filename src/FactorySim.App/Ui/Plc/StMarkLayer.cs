using System;
using System.Collections.Generic;
using Godot;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 74: the layer over an <see cref="StEditor"/> that draws the underline under the place of every message. A script's own drawing in a
/// <see cref="CodeEdit"/> comes before the text and its background and is painted over, so the underline lives in a child control, like the
/// labels of <see cref="StLiveLayer"/>. It takes no mouse input (a click and the tooltip go through to the text) and draws again every frame
/// while the editor has marks, so the underlines follow the scrolling. Only the lines in view are looked at. The places (<see cref="StMark.Spans"/>)
/// and the colour (<see cref="StEditor.SignColour"/>) come from the editor; this layer only decides where on the screen they are drawn.
/// </summary>
public partial class StMarkLayer : Control
{
    /// <summary>The thickness of the line in pixels; two whole pixels stay sharp and are easy to see on a dark background.</summary>
    private const float Thickness = 2;

    /// <summary>The least length of an underline in pixels, for a place that has no width (an empty line).</summary>
    private const float MinLength = 4;

    private readonly List<StUnderline> _underlines = new();
    private readonly List<int> _drawnLines = new();

    public StMarkLayer()
    {
        Name = "MarkLayer";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        SetProcess(false);
    }

    /// <summary>How many underlines the last draw put on screen, for the self-test (a place outside the view is skipped).</summary>
    public int Drawn { get; private set; }

    /// <summary>The lines (0-based) that have an underline on screen, for the self-test.</summary>
    public IReadOnlyList<int> DrawnLines => _drawnLines;

    /// <summary>The underlines of the last draw, in the coordinates of this layer, for the self-test.</summary>
    public IReadOnlyList<StUnderline> Underlines => _underlines;

    /// <summary>How many times the layer has drawn.</summary>
    public long Draws { get; private set; }

    /// <summary>The marks changed: draw again, and draw every frame from now on if there are any.</summary>
    public void Refresh()
    {
        SetProcess(GetParent() is StEditor { Marks.Count: > 0 });
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
        {
            QueueRedraw();
        }
    }

    public override void _Draw()
    {
        Draws++;
        Drawn = 0;
        _underlines.Clear();
        _drawnLines.Clear();
        if (GetParent() is not StEditor editor || editor.Marks.Count == 0)
        {
            return;
        }

        Font font = editor.GetThemeFont("font");
        int size = editor.GetThemeFontSize("font_size");
        int first = editor.GetFirstVisibleLine();
        int last = Math.Min(editor.GetLastFullVisibleLine() + 1, editor.GetLineCount() - 1);          // one more: a line half in view shows, too

        // Where the text of a line starts: after the gutters and the margin of the editor, less what is scrolled away sideways. The underline is cut
        // off there, and at the scroll bar. (The x of GetRectAtLineColumn is not used for a column: for a column after the first it is that of the
        // character before it, see TROUBLESHOOTING; the width of the text in front of the column is measured with the font of the editor instead.)
        float textLeft = editor.GetTotalGutterWidth() + editor.GetThemeStylebox("normal").GetMargin(Side.Left);
        float origin = textLeft - editor.ScrollHorizontal;
        float right = Size.X - (editor.GetVScrollBar() is { Visible: true } bar ? bar.Size.X : 0);
        foreach (KeyValuePair<int, StMark> pair in editor.Marks)
        {
            int line = pair.Key;
            if (line < first || line > last)
            {
                continue;
            }

            Rect2I row = editor.GetRectAtLineColumn(line, 0);
            if (row.Size.Y <= 0 || row.Position.Y < 0)
            {
                continue;       // the line is not in view
            }

            string text = editor.GetLine(line);
            Color colour = StEditor.SignColour(pair.Value.Severity);
            bool drawn = false;
            foreach ((int column, int length) in pair.Value.Spans)
            {
                (int from, int to) = Place(text.Length, column, length);
                float x1 = Math.Max(origin + Width(font, size, text[..from]), textLeft);
                float x2 = Math.Min(Math.Max(origin + Width(font, size, text[..to]), x1 + MinLength), right);
                if (x2 <= x1)
                {
                    continue;       // scrolled out of the text area
                }

                float y = row.Position.Y + row.Size.Y - 1;          // the last two pixel rows of the line
                DrawLine(new Vector2(x1, y), new Vector2(x2, y), colour, Thickness);
                _underlines.Add(new StUnderline(line, from, to, x1, x2, y, colour));
                Drawn++;
                drawn = true;
            }

            if (drawn)
            {
                _drawnLines.Add(line);
            }
        }
    }

    private static float Width(Font font, int size, string text) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    /// <summary>
    /// The columns (0-based, <c>to</c> is after the last character) that a place covers on a line of this length: the place itself, cut to the line,
    /// or, for a place that is empty or behind the end of the line (a missing <c>;</c> is reported on the first column after the last token), the last
    /// character of the line.
    /// </summary>
    public static (int From, int To) Place(int lineLength, int column, int length)
    {
        int from = Math.Clamp(column, 0, lineLength);
        int to = Math.Clamp(column + Math.Max(length, 1), from, lineLength);
        if (to <= from)
        {
            from = Math.Max(0, lineLength - 1);
            to = lineLength;
        }

        return (from, to);
    }
}

/// <summary>
/// One underline as it was drawn: the line and the columns it covers (0-based, <c>To</c> after the last character), the horizontal extent and the
/// vertical middle (pixels in the layer) and its colour.
/// </summary>
public readonly record struct StUnderline(int Line, int From, int To, float Left, float Right, float Y, Color Colour);
