using System;
using System.Linq;
using FactorySim.App.Ui.Plc;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", plan 74: the underline under the place of a message. Headless there is no drawing, so only the layer is looked at (a child of
/// the editor that lets the mouse through and draws every frame). With a window the layer counts what it put on screen, and the picture of the
/// window is read back: at every underline the colour of the message must be in the row of pixels where the layer says it drew the line. The
/// drawing of the editor's own script was in the picture of the window, too, with the same counter, and showed nothing (see TROUBLESHOOTING).
/// </summary>
public partial class SelfTest
{
    /// <summary>How far a colour of the picture may be from the colour of the message, per channel (0 to 1).</summary>
    private const float PlcWinUnderlineTolerance = 0.06f;

    /// <summary>How far an underline may be from the edge of a character, in pixels (the sizes the editor reports are whole numbers).</summary>
    private const float PlcWinUnderlineSlack = 2.5f;

    /// <summary>
    /// Checks the underlines of an editor that has marks and has had a few frames to draw them. <paramref name="what"/> says which message it is;
    /// <paramref name="shotSuffix"/> is the end of the name of the picture of the window to save, or null for none.
    /// </summary>
    private void PlcWinUnderlines(StEditor editor, string what, string? shotSuffix)
    {
        StMarkLayer? layer = editor.MarkLayer;
        PlcWinCheck($"{what}: the underline is drawn by a layer over the editor that lets the mouse through and draws every frame",
            layer is { MouseFilter: Control.MouseFilterEnum.Ignore } && ReferenceEquals(layer.GetParent(), editor) && layer.IsProcessing() && editor.Marks.Count > 0);
        if (layer is null)
        {
            return;
        }

        int first = editor.GetFirstVisibleLine();
        int last = editor.GetLastFullVisibleLine();
        int expected = editor.Marks.Where(pair => pair.Key >= first && pair.Key <= last).Sum(pair => pair.Value.Spans.Count);
        GD.Print($"SELFTEST plcwin {what}: lines {first + 1} to {last + 1} in view, {editor.Marks.Count} marked, {layer.Drawn} underlines drawn, {expected} expected (headless={PlcWinHeadless})");
        PlcWinCheck($"{what}: with a display every place of a message in view has an underline on screen ({layer.Drawn} of {expected})",
            PlcWinHeadless || (expected > 0 && layer.Drawn == expected));
        PlcWinCheck($"{what}: the underlines are on lines in view and on lines that have a mark",
            PlcWinHeadless || (layer.DrawnLines.Count > 0 && layer.DrawnLines.All(line => line >= first && line <= last + 1 && editor.Marks.ContainsKey(line))));
        if (PlcWinHeadless)
        {
            return;
        }

        // The picture of the window: the colour of the message, along the whole length of every underline.
        Image image = PlcWin.GetTexture().GetImage();
        Vector2 origin = layer.GlobalPosition;
        GD.Print($"SELFTEST plcwin {what}: picture {image.GetWidth()}x{image.GetHeight()} px, window {PlcWin.Size.X}x{PlcWin.Size.Y}, layer at {origin.X}, {origin.Y} size {layer.Size.X}x{layer.Size.Y}, scale {PlcWin.ContentScaleFactor}");
        foreach (StUnderline underline in layer.Underlines)
        {
            (float left, float right) = PlcWinCharEdges(editor, underline);
            PlcWinCheck($"{what}: the underline of line {underline.Line + 1} runs from column {underline.From + 1} to {underline.To}, between the edges of those characters ({underline.Left:0.0} to {underline.Right:0.0} px, the editor says {left:0.0} to {right:0.0})",
                underline.To <= underline.From || (Math.Abs(underline.Left - left) <= PlcWinUnderlineSlack && Math.Abs(underline.Right - right) <= PlcWinUnderlineSlack));
            (int seen, int total) = PlcWinUnderlineSeen(image, origin, underline);
            PlcWinCheck($"{what}: the picture of the window has the colour of the message under line {underline.Line + 1}, from {underline.Left:0} to {underline.Right:0} px ({seen} of {total} px)",
                total > 0 && seen >= total * 0.9);
        }

        if (shotSuffix is not null && _screenshotPath is not null)
        {
            string path = System.IO.Path.ChangeExtension(_screenshotPath, null) + shotSuffix + System.IO.Path.GetExtension(_screenshotPath);
            Error error = image.SavePng(path);
            GD.Print($"SELFTEST screenshot {path}: {error}");
        }
    }

    /// <summary>
    /// Where the editor puts the left edge of the first character of an underline and the right edge of its last one. <c>GetRectAtLineColumn(line, column)</c>
    /// is the rectangle of the character before the column (of the character at the column for column 0), so the left edge of the character at a column is
    /// the right edge of that rectangle; its width is a whole number, so the answer is good to a pixel.
    /// </summary>
    private static (float Left, float Right) PlcWinCharEdges(StEditor editor, StUnderline underline)
    {
        Rect2I first = editor.GetRectAtLineColumn(underline.Line, underline.From);
        Rect2I last = editor.GetRectAtLineColumn(underline.Line, underline.To);
        return (underline.From == 0 ? first.Position.X : first.Position.X + first.Size.X, last.Position.X + last.Size.X);
    }

    /// <summary>How many of the columns of an underline have the colour of the message in one of its two rows of pixels, and how many columns it has.</summary>
    private static (int Seen, int Total) PlcWinUnderlineSeen(Image image, Vector2 origin, StUnderline underline)
    {
        int x1 = (int)Math.Ceiling(origin.X + underline.Left);
        int x2 = (int)Math.Floor(origin.X + underline.Right);
        int row = (int)Math.Floor(origin.Y + underline.Y);          // the line is two pixels thick: the row of its middle and the one above
        int seen = 0;
        int total = 0;
        for (int x = Math.Max(x1, 0); x < Math.Min(x2, image.GetWidth()); x++)
        {
            total++;
            for (int y = row - 1; y <= row; y++)
            {
                if (y >= 0 && y < image.GetHeight() && PlcWinSameColour(image.GetPixel(x, y), underline.Colour))
                {
                    seen++;
                    break;
                }
            }
        }

        return (seen, total);
    }

    private static bool PlcWinSameColour(Color a, Color b) =>
        Math.Abs(a.R - b.R) <= PlcWinUnderlineTolerance && Math.Abs(a.G - b.G) <= PlcWinUnderlineTolerance && Math.Abs(a.B - b.B) <= PlcWinUnderlineTolerance;
}
