using System;
using System.Collections.Generic;
using FactorySim.Core.Plc;
using Godot;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plans 66 and 67: the layer over an <see cref="StEditor"/> that draws a label behind the end of a line, for the lines that show. It takes no
/// mouse input (a click goes through to the text) and draws again every frame while it has labels, so the labels follow the scrolling. Only the
/// lines that are in view are looked at, so a long program costs no more than a short one. A label of the body has pieces with a colour of
/// their own (<c>TRUE</c> green, <c>FALSE</c> grey); a label that does not fit beside its line is cut off with dots, and one with no room at all is left out.
/// </summary>
public partial class StLiveLayer : Control
{
    /// <summary>Space between the end of a line and its label, in pixels.</summary>
    private const float Gap = 18;

    /// <summary>The least room a label needs beside its line, in pixels; with less it is left out.</summary>
    private const float MinRoom = 40;

    private const string Dots = "…";

    private IReadOnlyDictionary<int, LiveLabel> _labels = new Dictionary<int, LiveLabel>();
    private readonly List<int> _drawnLines = new();

    public StLiveLayer()
    {
        Name = "LiveLayer";
        MouseFilter = MouseFilterEnum.Ignore;
        SetAnchorsPreset(LayoutPreset.FullRect);
        SetProcess(false);
    }

    /// <summary>The labels now, by line (0-based).</summary>
    public IReadOnlyDictionary<int, LiveLabel> Labels => _labels;

    /// <summary>How many labels the last draw put on screen, for the self-test (a label with no room beside its line is skipped).</summary>
    public int Drawn { get; private set; }

    /// <summary>The lines (0-based) whose label the last draw put on screen, for the self-test.</summary>
    public IReadOnlyList<int> DrawnLines => _drawnLines;

    /// <summary>How many of the drawn labels were cut off with dots because the line is long and the window narrow.</summary>
    public int Cut { get; private set; }

    /// <summary>How many lines the last draw asked the editor about: the lines in view, not all of them.</summary>
    public int Looked { get; private set; }

    /// <summary>How many times the layer has drawn, and the time it took together in milliseconds: the self-test divides one by the other to measure the cost of the labels.</summary>
    public long Draws { get; private set; }

    public double DrawMsTotal { get; private set; }

    public void SetLabels(IReadOnlyDictionary<int, LiveLabel> labels)
    {
        _labels = labels;
        SetProcess(labels.Count > 0);
        QueueRedraw();
    }

    public override void _Process(double delta)
    {
        if (IsVisibleInTree())
        {
            QueueRedraw();
        }
    }

    private static Color ToneColour(LiveTone tone) => tone switch
    {
        LiveTone.On => Shell.Good,
        LiveTone.Off => Shell.Muted with { A = 0.75f },
        _ => Shell.Accent,
    };

    private static float Width(Font font, int size, string text) => font.GetStringSize(text, HorizontalAlignment.Left, -1, size).X;

    public override void _Draw()
    {
        ulong began = Time.GetTicksUsec();
        DrawLabels();
        Draws++;
        DrawMsTotal += (Time.GetTicksUsec() - began) / 1000.0;
    }

    private void DrawLabels()
    {
        Drawn = 0;
        Cut = 0;
        Looked = 0;
        _drawnLines.Clear();
        if (_labels.Count == 0 || GetParent() is not StEditor editor)
        {
            return;
        }

        Font font = editor.GetThemeFont("font");
        int size = editor.GetThemeFontSize("font_size");
        int first = editor.GetFirstVisibleLine();
        int last = Math.Min(editor.GetLastFullVisibleLine() + 1, editor.GetLineCount() - 1);          // one more: a line half in view shows, too
        for (int line = Math.Max(first, 0); line <= last; line++)
        {
            if (!_labels.TryGetValue(line, out LiveLabel? label))
            {
                continue;
            }

            Looked++;
            Rect2I end = editor.GetRectAtLineColumn(line, editor.GetLine(line).Length);
            if (end.Size.Y <= 0 || end.Position.X < 0 || end.Position.Y < 0)
            {
                continue;       // the line is not in view
            }

            float x = end.Position.X + Gap;
            float right = Size.X - (editor.GetVScrollBar() is { Visible: true } bar ? bar.Size.X : 0);          // not over the scroll bar
            float room = right - x - 8;
            if (room < MinRoom)
            {
                continue;       // no room beside the text
            }

            IReadOnlyList<LiveSegment> pieces = label.Segments ?? new[] { new LiveSegment(label.Text, label.Tone) };
            float total = 0;
            foreach (LiveSegment piece in pieces)
            {
                total += Width(font, size, piece.Text);
            }

            bool cut = total > room;
            float baseline = end.Position.Y + ((end.Size.Y - font.GetHeight(size)) / 2f) + font.GetAscent(size);
            float used = cut ? Math.Min(total, room) : total;
            DrawRect(new Rect2(x - 4, end.Position.Y, used + 8, end.Size.Y), new Color(0.05f, 0.06f, 0.08f, 0.85f));
            float at = x;
            float left = cut ? room - Width(font, size, Dots) : room;
            foreach (LiveSegment piece in pieces)
            {
                string text = piece.Text;
                float width = Width(font, size, text);
                if (width > left)
                {
                    text = Fit(font, size, text, left);
                    width = Width(font, size, text);
                }

                if (text.Length > 0)
                {
                    DrawString(font, new Vector2(at, baseline), text, HorizontalAlignment.Left, -1, size, ToneColour(piece.Tone));
                }

                at += width;
                left -= width;
                if (text.Length < piece.Text.Length)
                {
                    break;
                }
            }

            if (cut)
            {
                DrawString(font, new Vector2(at, baseline), Dots, HorizontalAlignment.Left, -1, size, ToneColour(LiveTone.Neutral));
                Cut++;
            }

            Drawn++;
            _drawnLines.Add(line);
        }
    }

    /// <summary>The longest start of a text that is not wider than the room (binary search; the text is short).</summary>
    private static string Fit(Font font, int size, string text, float room)
    {
        int low = 0;
        int high = text.Length;
        while (low < high)
        {
            int mid = (low + high + 1) / 2;
            if (Width(font, size, text[..mid]) <= room)
            {
                low = mid;
            }
            else
            {
                high = mid - 1;
            }
        }

        return text[..low];
    }
}
