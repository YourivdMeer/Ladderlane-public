using System;
using System.Diagnostics;
using System.Linq;
using FactorySim.App.Ui.Plc;
using FactorySim.Core.Iec;
using FactorySim.Core.Plc;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin", plan 67 (step 5 of the design, the second half): the live values behind the lines of the body while the sorter runs. One
/// label per line with a variable and none on a line without one, with the values of the live table and a colour of their own for TRUE and
/// FALSE; a layer over the editor that lets the mouse through; with a display the label of the counter is on screen, and with the body made so
/// small that it scrolls, only the lines in view are looked at and the labels follow the scrolling; a body that was typed over since the load has
/// no labels (the declaration keeps its own) and typed back they return without reading the text again; the time of a refresh; and with a
/// window a picture. The phases of this plan are 110 to 119; they run in the middle of the live phases of plan 66 (see <c>PlcWinLiveStepped</c>).
/// </summary>
public partial class SelfTest
{
    /// <summary>The first phase of the labels in the body.</summary>
    private const int PlcWinWatchFirst = 110;

    private int _pwwCounterLine;
    private int _pwwParses;
    private ulong _pwwFrameStart;
    private ulong _pwwFrames;
    private long _pwwDraws;
    private int _pwwSplit;
    private double _pwwDrawMs;

    private void RunPlcWinWatchFrame()
    {
        switch (_pwPhase)
        {
            case PlcWinWatchFirst:
                PlcWinWatchLabels();
                break;
            case PlcWinWatchFirst + 1:
                PlcWinWatchSmall();
                break;
            case PlcWinWatchFirst + 2:
                PlcWinWatchScrolled();
                break;
            case PlcWinWatchFirst + 3:
                PlcWinWatchBack();
                break;
            case PlcWinWatchFirst + 4:
                PlcWinWatchDrawn();
                break;
            case PlcWinWatchFirst + 5:
                PlcWinWatchTyped();
                break;
        }
    }

    private static int PlcWinLineOf(StEditor editor, string needle)
    {
        for (int line = 0; line < editor.GetLineCount(); line++)
        {
            if (editor.GetLine(line).Contains(needle, StringComparison.Ordinal))
            {
                return line;
            }
        }

        return -1;
    }

    private static LiveTone PlcWinToneOf(string value) => value == "TRUE" ? LiveTone.On : LiveTone.Off;

    private void PlcWinWatchLabels()
    {
        PlcWorkbench bench = PlcBench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        bench.RefreshLive();
        StEditor body = view.Body;
        _pwwCounterLine = PlcWinLineOf(body, "nSorted := nSorted + 1;");
        int stopLine = PlcWinLineOf(body, "IF IO.iStop OR NOT IO.iSimRunning THEN");
        GD.Print($"SELFTEST plcwin watch body: {body.GetLineCount()} lines, the counter on line {_pwwCounterLine + 1}, {body.LiveLabels.Count} labels");
        PlcWinCheck("the sorter is in RUN and its body is the one that was loaded", Main.PlcState == PlcRunState.Run && _pwwCounterLine > 0 && stopLine >= 0);

        // The labels: one per line that has a variable, none on the others.
        var names = StWatch.VariablesPerLine(body.Text);
        PlcWinCheck($"there is a label on each of the {names.Count} lines of the body with a variable, and on no other",
            body.LiveLabels.Count == names.Count && names.Keys.All(line => body.LiveLabels.ContainsKey(line - 1)));
        PlcWinCheck("no label on a comment line, a blank line or a line with only END_IF or END_CASE",
            Enumerable.Range(0, body.GetLineCount()).Where(line => body.GetLine(line).Trim() is "" or "END_IF" or "END_CASE" || body.GetLine(line).TrimStart().StartsWith("(*", StringComparison.Ordinal))
                .All(line => !body.LiveLabels.ContainsKey(line)));

        // The values are those of the live table, read in this frame.
        string counter = bench.LiveRowOf("nSorted")!.Value;
        PlcWinCheck($"the label on the line of the counter says the value of the live table ('{(body.LiveLabels.TryGetValue(_pwwCounterLine, out LiveLabel? c) ? c.Text : "-")}')",
            c is not null && c.Text == "nSorted = " + counter);
        LiveRow stop = bench.LiveRowOf("IO.iStop")!;
        LiveRow running = bench.LiveRowOf("IO.iSimRunning")!;
        LiveLabel both = body.LiveLabels[stopLine];
        PlcWinCheck($"a line with two variables names both with their values ('{both.Text}')",
            both.Text == $"IO.iStop = {stop.Value}, IO.iSimRunning = {running.Value}");
        PlcWinCheck("TRUE and FALSE have a colour of their own inside the label, the names do not",
            both.Segments is { } pieces && string.Concat(pieces.Select(p => p.Text)) == both.Text
            && pieces.Count(p => p.Text is "TRUE" or "FALSE") == 2 && pieces.Where(p => p.Text is "TRUE" or "FALSE").All(p => p.Tone == PlcWinToneOf(p.Text))
            && pieces.Where(p => p.Text.EndsWith(" = ", StringComparison.Ordinal)).All(p => p.Tone == LiveTone.Neutral));

        // The layer.
        PlcWinCheck("the labels are drawn by a layer over the body that lets the mouse through and has the same labels",
            body.LiveLayer is { MouseFilter: Control.MouseFilterEnum.Ignore } layer && ReferenceEquals(layer.GetParent(), body) && layer.Labels.Count == body.LiveLabels.Count);
        PlcWinCheck("the declaration keeps its 3 labels of plan 66", view.Declaration.LiveLabels.Count == 3);

        _pwwParses = bench.WatchParses;
        PlcWinCheck("the variables per line were read from the loaded text, once", _pwwParses >= 1);

        // The body is made so small that it scrolls: the layer must look at the lines in view only.
        _pwwSplit = view.SplitOffset;
        view.SplitOffset = 100000;
        PlcWinGo(PlcWinWatchFirst + 1, 4);
    }

    private void PlcWinWatchSmall()
    {
        PlcWorkbench bench = PlcBench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        StEditor body = view.Body;
        body.SetLineAsFirstVisible(_pwwCounterLine);
        body.Mark(0, 0, 3, IecSeverity.Warning, "plan 74: a place above the view");          // plan 74: two marks to follow the scrolling, taken away again in PlcWinWatchBack
        body.Mark(_pwwCounterLine, 0, 4, IecSeverity.Info, "plan 74: a place in view");
        bench.RefreshLive();
        PlcWinGo(PlcWinWatchFirst + 2, 1);
    }

    private void PlcWinWatchScrolled()
    {
        PlcWorkbench bench = PlcBench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        StEditor body = view.Body;
        StLiveLayer layer = body.LiveLayer!;
        int first = body.GetFirstVisibleLine();
        int last = body.GetLastFullVisibleLine();
        int visible = last - first + 1;
        GD.Print($"SELFTEST plcwin watch small body: lines {first + 1} to {last + 1} in view of {body.GetLineCount()}; the layer looked at {layer.Looked}, drew {layer.Drawn} (headless={PlcWinHeadless})");
        PlcWinCheck($"the body scrolls now: only {visible} of its {body.GetLineCount()} lines are in view", visible < body.GetLineCount() - 5 && first == _pwwCounterLine);
        if (!PlcWinHeadless)
        {
            PlcWinCheck("with a display the layer looks at the lines in view only, not at all the labels",
                layer.Looked > 0 && layer.Looked <= visible + 1 && layer.Looked < body.LiveLabels.Count);
            PlcWinCheck("the label of the counter, the first line in view, is on screen", layer.DrawnLines.Contains(_pwwCounterLine));
            PlcWinCheck("every label on screen is on a line in view", layer.DrawnLines.Count > 0 && layer.DrawnLines.All(line => line >= first && line <= last + 1));
        }

        PlcWinUnderlines(body, "scrolled to the counter", null);          // plan 74: the mark on the counter's line is underlined, the one above the view is not
        PlcWinCheck("the mark above the view is not underlined, the one on the counter's line is",
            PlcWinHeadless || (body.MarkLayer is { } marks && marks.DrawnLines.Contains(_pwwCounterLine) && !marks.DrawnLines.Contains(0)));

        // Scroll to the top: the labels follow, the old ones are gone.
        body.SetLineAsFirstVisible(0);
        PlcWinGo(PlcWinWatchFirst + 3, 1);
    }

    private void PlcWinWatchBack()
    {
        PlcWorkbench bench = PlcBench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        StEditor body = view.Body;
        StLiveLayer layer = body.LiveLayer!;
        int first = body.GetFirstVisibleLine();
        int last = body.GetLastFullVisibleLine();
        if (!PlcWinHeadless)
        {
            PlcWinCheck("scrolled to the top the labels follow: only lines of the new view, and not the counter's", first == 0 && layer.DrawnLines.Count > 0
                && layer.DrawnLines.All(line => line >= first && line <= last + 1) && !layer.DrawnLines.Contains(_pwwCounterLine));
        }

        PlcWinUnderlines(body, "scrolled to the top", null);          // plan 74: now the mark on line 1 is underlined and the counter's is not
        PlcWinCheck("the underlines follow the scrolling: line 1 now, not the counter's line",
            PlcWinHeadless || (body.MarkLayer is { } marks && marks.DrawnLines.Contains(0) && !marks.DrawnLines.Contains(_pwwCounterLine)));
        body.ClearMarks();
        PlcWinCheck("without marks the layer of the underlines has stopped", body.MarkLayer is { } stopped && !stopped.IsProcessing() && body.Marks.Count == 0);

        // The body gets its room back and the counter is put in the middle; a picture comes from here.
        view.SplitOffset = _pwwSplit;
        body.SetLineAsCenterVisible(_pwwCounterLine);
        _pwwFrameStart = Time.GetTicksMsec();
        _pwwFrames = Engine.GetProcessFrames();
        _pwwDraws = layer.Draws;
        _pwwDrawMs = layer.DrawMsTotal;
        PlcWinGo(PlcWinWatchFirst + 4, 90);
    }

    private void PlcWinWatchDrawn()
    {
        PlcWorkbench bench = PlcBench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        StEditor body = view.Body;
        StLiveLayer layer = body.LiveLayer!;
        double frames = Engine.GetProcessFrames() - _pwwFrames;
        double frameMs = (Time.GetTicksMsec() - _pwwFrameStart) / Math.Max(frames, 1);
        int visible = body.GetLastFullVisibleLine() - body.GetFirstVisibleLine() + 1;
        double drawMs = (layer.DrawMsTotal - _pwwDrawMs) / Math.Max(layer.Draws - _pwwDraws, 1);
        GD.Print($"SELFTEST plcwin watch frames: {frames} frames in {Time.GetTicksMsec() - _pwwFrameStart} ms = {frameMs:0.0} ms per frame with {body.LiveLabels.Count} labels, {layer.Drawn} on screen, {layer.Cut} cut off, {visible} lines in view (headless={PlcWinHeadless})");
        GD.Print($"SELFTEST plcwin watch layer: {layer.Draws - _pwwDraws} draws, {drawMs:0.000} ms per draw of the layer");
        PlcWinCheck($"the layer draws every frame while it has labels and a draw takes {drawMs:0.000} ms", layer.Draws - _pwwDraws >= frames / 2 && drawMs < 5);
        if (!PlcWinHeadless)
        {
            int middle = _pwwCounterLine;
            PlcWinCheck($"with the room back the label of the counter is on screen ({layer.Drawn} labels drawn)", layer.DrawnLines.Contains(middle));
            if (_screenshotPath is not null)
            {
                string path = System.IO.Path.ChangeExtension(_screenshotPath, null) + "_plcwin_watch" + System.IO.Path.GetExtension(_screenshotPath);
                Error error = PlcWin.GetTexture().GetImage().SavePng(path);
                GD.Print($"SELFTEST screenshot {path}: {error}");
            }
        }

        // What a refresh costs, with the labels of the body in it.
        var watch = Stopwatch.StartNew();
        const int Refreshes = 100;
        for (int i = 0; i < Refreshes; i++)
        {
            bench.RefreshLive();
        }

        double refreshMs = watch.Elapsed.TotalMilliseconds / Refreshes;
        GD.Print($"SELFTEST plcwin watch refresh: {refreshMs:0.000} ms per RefreshLive with the labels of the declaration and the body");
        PlcWinCheck($"a refresh with the labels takes {refreshMs:0.000} ms, and the text of the body was not read again",
            refreshMs < 25 && bench.WatchParses == _pwwParses);

        // A body that was typed over since the load has no labels, the declaration keeps its own; typed back they return.
        string original = body.Text;
        PlcWinType(body, "(* a note *)\n" + original);
        bench.RefreshLive();
        PlcWinCheck("a body that changed since the load has no labels, and the declaration keeps its 3",
            body.LiveLabels.Count == 0 && view.Declaration.LiveLabels.Count == 3);
        PlcWinType(body, original);
        bench.RefreshLive();
        PlcWinCheck("typed back, the labels come back, still without reading the text again", body.LiveLabels.Count > 0 && bench.WatchParses == _pwwParses);
        PlcWinGo(PlcWinWatchFirst + 5, 2);
    }

    private void PlcWinWatchTyped()
    {
        PlcWorkbench bench = PlcBench;
        PouView view = bench.ViewOf(Main.PlcProject.Main)!;
        StEditor body = view.Body;
        bench.RefreshLive();
        string counter = bench.LiveRowOf("nSorted")!.Value;
        PlcWinCheck($"the label of the counter still follows the table ('{counter}')",
            body.LiveLabels.TryGetValue(_pwwCounterLine, out LiveLabel? label) && label.Text == "nSorted = " + counter);

        // On to the drain of the live phases: they wait for the lane to count the boxes and have 60 seconds from here.
        _pwlStarted = Time.GetTicksMsec();
        PlcWinGo(PlcWinLiveFirst + 4, 1);
    }
}
