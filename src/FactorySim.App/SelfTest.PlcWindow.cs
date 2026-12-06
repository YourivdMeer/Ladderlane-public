using System;
using FactorySim.App.Ui.Plc;
using FactorySim.Core;
using FactorySim.Core.Plc;
using FactorySim.Core.Settings;
using Godot;

namespace FactorySim.App;

/// <summary>
/// Self-test "plcwin" (plan 61): the programming window of the built-in PLC and the measurements of the design (§ 0).
/// 1. MVP scene, the window opens, has its title and its content. 2. Signals, a C# syntax highlighter, the rectangle of a
/// character, a gutter and code completion work in the window. 3. A key typed in the window never reaches the main window
/// (a "." does no Step), with the main window as the control. 4. A menu of the window stays inside it. 5. Between a window
/// of the operating system and a floating window and back. 6. Closing hides it, the settings keep place, size and choice,
/// and applying them opens it again. Headless the window is always embedded; with a window it must be native.
/// </summary>
public partial class SelfTest
{
    private int _pwPhase;
    private int _pwWait;
    private bool _pwPass = true;
    private CodeEdit? _pwEdit;
    private StHighlighter? _pwHighlighter;
    private Button? _pwButton;
    private VBoxContainer? _pwProbeBox;
    private bool _pwPressed;
    private bool _pwTextChanged;
    private int _pwGutterBefore;
    private ulong _pwFpsStart;
    private ulong _pwFpsFrames;

    private static bool PlcWinHeadless => DisplayServer.GetName() == "headless";

    private void RunPlcWinFrame()
    {
        if (_pwWait > 0)
        {
            _pwWait--;
            return;
        }

        if (_pwPhase is >= PlcWinCheckMarkFirst and <= PlcWinCheckMarkFirst + 1)
        {
            RunPlcWinCheckMarkFrame();     // plan 74: the underline of the message of Controleren
            return;
        }

        if (_pwPhase >= PlcWinWatchFirst)
        {
            RunPlcWinWatchFrame();         // plan 67: the labels in the body
            return;
        }

        if (_pwPhase >= PlcWinLiveFirst)
        {
            RunPlcWinLiveFrame();          // plan 66: the live values
            return;
        }

        switch (_pwPhase)
        {
            case 0:
                PlcWinOpen();
                break;
            case 1:
                PlcWinContent();
                break;
            case 2:
                PlcWinProbe();
                break;
            case 3:
                PlcWinMenuAndEmbed();
                break;
            case 4:
                PlcWinBackToNative();
                break;
            case 5:
                PlcWinCloseAndSettings();
                break;
            case 6:
                PlcWinEditor();
                break;
            case 7:
                PlcWinEditorCaret();
                break;
            case 8:
                PlcWinCheckPhase();
                break;
            case 9:
                PlcWinLivePhase();
                break;
            case 10:
                PlcWinCompletionPhase();
                break;
            case 11:
                PlcWinRunSetup();
                break;
            case 12:
                PlcWinRunStart();
                break;
            case 13:
                PlcWinRunSort();
                break;
            case 14:
                PlcWinRunClosed();
                break;
            case 15:
                PlcWinRunChanged();
                break;
            case 16:
                PlcWinRunNew();
                break;
            case 17:
                PlcWinRunStopped();
                break;
            case >= PlcWinIoFirstPhase and < PlcWinSaveFirstPhase:
                RunPlcWinIoFrame();                  // plan 65: step 8 of the design, in SelfTest.PlcWindow.Io.cs
                break;
            case >= PlcWinStFirstPhase and < PlcWinLiveFirst:
                RunPlcWinStFileFrame();              // plan 69: the program on its own, phases 90 to 99, in SelfTest.PlcWindow.StFile.cs
                break;
            default:
                RunPlcWinSaveFrame();                // plan 68: the phases from 80 on, in SelfTest.PlcWindow.Save.cs
                break;
        }
    }

    /// <summary>A key from the operating system into a window: the input of that window, then its unhandled input (one call in Godot 4.7.2).</summary>
    private static void PlcWinSend(Viewport viewport, InputEvent @event) => viewport.PushInput(@event);

    private void PlcWinGo(int phase, int waitFrames)
    {
        _pwPhase = phase;
        _pwWait = waitFrames;
    }

    private void PlcWinCheck(string what, bool ok)
    {
        GD.Print($"SELFTEST plcwin {what}: {(ok ? "ok" : "FAILED")}");
        _pwPass &= ok;
    }

    private PlcWindow PlcWin => Main.PlcWindowNode!;

    private void PlcWinOpen()
    {
        Editor.SetDesignMode(true);
        PlcWinCheck("MVP scene opened", Editor.LoadFrom("res://scenes/mvp_sorting.fsscene.json") is null);
        PlcWinCheck("no window and no saved place before the first opening",
            Main.PlcWindowNode is null && Main.CaptureSettings().PlcWindow is null && !Main.PlcWindowEmbeddedChoice);

        Main.Hud.PlcProgramButton.EmitSignal(BaseButton.SignalName.Pressed);      // plan 70: the button in the main window
        PlcWindow window = Main.PlcWindowNode!;
        PlcWinCheck("the button opens the window", window.Visible && ReferenceEquals(window, Main.PlcWindowNode));
        PlcWinCheck($"title with the scene name ('{window.Title}')",
            window.Title.Contains(Main.Scene.Name, StringComparison.Ordinal) && window.Title.Contains(AppInfo.Name, StringComparison.Ordinal)
            && window.Title == T("plc.window.title", Main.Scene.Name));
        PlcWinGo(1, 5);
    }

    private void PlcWinContent()
    {
        PlcWindow window = PlcWin;
        bool embedded = window.IsEmbedded();
        GD.Print($"SELFTEST plcwin window: headless={PlcWinHeadless} embedded={embedded} position={window.Position} size={window.Size} screen={window.CurrentScreen}");
        PlcWinCheck(PlcWinHeadless ? "headless: the window is embedded in the main window" : "with a display: the window is a window of the operating system",
            PlcWinHeadless ? embedded : !embedded);
        PlcWinCheck("the workbench fills the window",
            window.Workbench.IsInsideTree() && (int)window.Workbench.Size.X == window.Size.X && (int)window.Workbench.Size.Y == window.Size.Y);
        PlcWinCheck("the window has a minimum size and is not larger than the first place",
            window.MinSize.X > 0 && window.Size.X >= window.MinSize.X);
        PlcWinCheck("the PLC did not start by itself", !Main.Sim.IsRunning && Main.Link is not FactorySim.Core.Plc.EmbeddedPlcLink);

        // 2. What the editor of the next plans needs, in this window.
        _pwEdit = new CodeEdit { Name = "ProbeEdit", Text = "x := 1;\nCALL y;", SizeFlagsVertical = Control.SizeFlags.ExpandFill };
        _pwHighlighter = new StHighlighter();
        _pwEdit.SyntaxHighlighter = _pwHighlighter;
        _pwGutterBefore = _pwEdit.GetGutterCount();
        _pwEdit.AddGutter();
        _pwEdit.SetGutterType(_pwGutterBefore, TextEdit.GutterType.String);
        _pwEdit.SetGutterWidth(_pwGutterBefore, 24);
        _pwEdit.SetGutterName(_pwGutterBefore, "plcwin");
        _pwEdit.SetLineGutterText(0, _pwGutterBefore, "●");
        _pwEdit.CodeCompletionEnabled = true;
        _pwEdit.AddCodeCompletionOption(CodeEdit.CodeCompletionKind.Variable, "bRun", "bRun");
        _pwEdit.UpdateCodeCompletionOptions(true);
        _pwEdit.TextChanged += () => _pwTextChanged = true;
        _pwButton = new Button { Text = "probe" };
        _pwButton.Pressed += () => _pwPressed = true;
        // The probe has the window to itself: the layout of the workbench is hidden meanwhile.
        window.Workbench.Visible = false;
        _pwProbeBox = new VBoxContainer { Name = "ProbeBox" };
        _pwProbeBox.SetAnchorsPreset(Control.LayoutPreset.FullRect);
        _pwProbeBox.AddChild(_pwButton);
        _pwProbeBox.AddChild(_pwEdit);
        window.AddChild(_pwProbeBox);
        _pwEdit.GrabFocus();
        _pwEdit.Text = "x := 1;\nCALL y;\nz";
        _pwEdit.EmitSignal(TextEdit.SignalName.TextChanged);
        _pwButton.EmitSignal(BaseButton.SignalName.Pressed);
        PlcWinGo(2, 4);
    }

    private void PlcWinProbe()
    {
        PlcWindow window = PlcWin;
        CodeEdit edit = _pwEdit!;
        PlcWinCheck("a button and a text change signal arrive in the window", _pwPressed && _pwTextChanged);
        PlcWinCheck($"the C# highlighter is called ({_pwHighlighter!.Calls} lines)", _pwHighlighter.Calls > 0);
        Rect2I rect = edit.GetRectAtLineColumn(1, 5);
        PlcWinCheck($"the rectangle of a character is known ({rect})", rect.Size.X > 0 && rect.Size.Y > 0);
        PlcWinCheck("a gutter of our own with text on a line",
            edit.GetGutterCount() == _pwGutterBefore + 1 && edit.GetLineGutterText(0, _pwGutterBefore) == "●");
        PlcWinCheck("code completion options can be set", edit.CodeCompletionEnabled);

        // 3. A key in this window does not reach Main._UnhandledInput. A Step only happens while paused.
        Editor.SetDesignMode(false);
        Main.Sim.Run();
        Main.Sim.Pause();
        GD.Print($"SELFTEST plcwin sim state {Main.Sim.State}, design mode {Editor.DesignMode}");
        Main.Sim.TakeStep();                 // clear what might be pending
        edit.Text = string.Empty;
        edit.GrabFocus();
        var period = new InputEventKey { PhysicalKeycode = Key.Period, Keycode = Key.Period, Unicode = '.', Pressed = true };
        PlcWinSend(window, period);
        bool leaked = Main.Sim.TakeStep();
        string typed = edit.Text;
        PlcWinCheck($"a '.' typed in the window gives no Step in the main window (text '{typed}')", !leaked);

        // The control: the same key into the main window does a Step. An open embedded window takes the keys of the main
        // window while it has the focus (that is how an embedded window works), so the control runs with the window closed.
        Main.ClosePlcWindow();
        Main.Sim.TakeStep();
        PlcWinSend(GetTree().Root, new InputEventKey { PhysicalKeycode = Key.Period, Keycode = Key.Period, Pressed = true });
        bool control = Main.Sim.TakeStep();
        PlcWinCheck("control: the same key in the main window is a Step", control);
        Main.OpenPlcWindow();

        _pwProbeBox!.QueueFree();
        window.Workbench.Visible = true;
        PlcWinGo(3, 2);
    }

    private void PlcWinMenuAndEmbed()
    {
        PlcWindow window = PlcWin;

        // 4. A menu of the window stays inside it (a PopupMenu is a window, too).
        var menu = new PopupMenu { Name = "ProbeMenu" };
        menu.AddItem("een");
        menu.AddItem("twee");
        window.AddChild(menu);
        menu.Popup(new Rect2I(40, 40, 160, 80));
        bool menuEmbedded = menu.IsEmbedded();
        bool menuVisible = menu.Visible;
        GD.Print($"SELFTEST plcwin menu: visible={menuVisible} embedded={menuEmbedded} (window embedded={window.IsEmbedded()})");
        PlcWinCheck("a menu of the window opens inside the window", menuVisible && menuEmbedded);
        menu.Hide();
        menu.QueueFree();

        // 5. Between a window of the operating system and a floating window.
        Main.SetPlcWindowEmbedded(true);
        PlcWinCheck("the choice 'in the main window' is taken and the window stays open", Main.PlcWindowEmbeddedChoice && window.Visible);
        PlcWinGo(4, 5);
    }

    private void PlcWinBackToNative()
    {
        PlcWindow window = PlcWin;
        PlcWinCheck("as a floating window: open, embedded, remembered as such",
            window.Visible && window.IsEmbedded() && Main.CaptureSettings().PlcWindow is { Embedded: true, Open: true });
        Main.SetPlcWindowEmbedded(false);
        _pwFpsStart = Time.GetTicksMsec();
        _pwFpsFrames = Engine.GetProcessFrames();
        PlcWinGo(5, 150);
    }

    private void PlcWinCloseAndSettings()
    {
        PlcWindow window = PlcWin;
        double seconds = (Time.GetTicksMsec() - _pwFpsStart) / 1000.0;
        double fps = (Engine.GetProcessFrames() - _pwFpsFrames) / Math.Max(seconds, 0.001);
        GD.Print($"SELFTEST plcwin fps with the 3D scene and the window open: {fps:0.0} (headless numbers mean little; the windowed run is the measure)");
        PlcWinCheck(PlcWinHeadless ? "back: still embedded without a display" : "back: a window of the operating system again",
            window.Visible && !Main.PlcWindowEmbeddedChoice && (PlcWinHeadless ? window.IsEmbedded() : !window.IsEmbedded()));

        PlcWindowState open = Main.CaptureSettings().PlcWindow!;
        PlcWinCheck($"settings while open: {open}", open.Open && !open.Embedded && open.Width >= AppSettings.MinPlcWindowSize && open.Height >= AppSettings.MinPlcWindowSize);

        // The close button of the window itself (a signal), after the window was moved: the new place is the one kept.
        window.Position = new Vector2I(window.Position.X - 40, window.Position.Y + 20);
        Vector2I moved = window.Position;
        window.EmitSignal(Window.SignalName.CloseRequested);
        PlcWinCheck("the close button hides the window; the simulation state is not touched", !window.Visible && Main.Sim.State == FactorySim.Core.SimState.Paused);
        PlcWindowState closed = Main.CaptureSettings().PlcWindow!;
        PlcWinCheck($"settings after the close button: not open, the moved place ({moved}) and the same size",
            !closed.Open && closed.X == moved.X && closed.Y == moved.Y && closed.Width == open.Width && closed.Height == open.Height);
        Main.OpenPlcWindow();
        PlcWinCheck("reopened on the moved place", window.Visible && (PlcWinHeadless || window.Position == moved));
        Main.ClosePlcWindow();

        Main.OpenPlcWindow();
        PlcWinCheck("opened again", window.Visible && ReferenceEquals(window, Main.PlcWindowNode));
        Main.ClosePlcWindow();

        // Applying settings that say 'open' opens it (the start of the app), without a file.
        AppSettings captured = Main.CaptureSettings() with { PlcWindow = closed with { Open = true } };
        Main.ApplySettings(captured, includeWindow: true);
        PlcWinCheck("applying settings with an open window opens it", window.Visible);
        PlcWinCheck("an old settings file without the window changes nothing in the pairs",
            AppSettings.FromPairs(new AppSettings().ToPairs()).PlcWindow is null);
        Main.ClosePlcWindow();
        Main.ApplySettings(new AppSettings(), includeWindow: false);

        PlcWinGo(6, 3);
    }

    private const string PlcWinSample =
        "(* start of a comment\nIF IO.bRun THEN\nend *) nCount := 16#FF; // note\nio.bOut := TRUE;";

    private void PlcWinEditor()
    {
        PlcWindow window = Main.OpenPlcWindow();
        PlcWorkbench bench = window.Workbench;
        PlcProject project = Main.PlcProject;
        PlcWinCheck("the workbench shows the program of the main window", ReferenceEquals(bench.Project, project));
        PlcWinCheck("the program has one POU, PLC_PRG, and the tree and tabs show it",
            project.Pous.Count == 1 && project.Main.Name == "PLC_PRG" && bench.PouTabs.GetTabCount() == 1
            && bench.ProjectTree.GetRoot().GetChildCount() == 2);
        PouView view = bench.ViewOf(project.Main)!;
        string title = bench.PouTabs.GetTabTitle(0);
        PlcWinCheck($"tab title names the POU, the kind and the language ('{title}')",
            title == PlcWorkbench.TabTitle(project.Main) && title.StartsWith("PLC_PRG · ", StringComparison.Ordinal) && title.EndsWith(" · ST", StringComparison.Ordinal));
        PlcWinCheck("a declaration above and a body below, with the declaration of a new PLC_PRG",
            view.Declaration.Text.Contains("VAR", StringComparison.Ordinal) && view.Body.Text.Length == 0
            && view.Declaration.GlobalPosition.Y < view.Body.GlobalPosition.Y);
        PlcWinCheck("line numbers, 4 spaces for a tab",
            view.Body.GuttersDrawLineNumbers && view.Body.IndentUseSpaces && view.Body.IndentSize == 4);
        PlcWinCheck("the status bar shows the cursor", bench.CursorText.Contains('1', StringComparison.Ordinal));

        // Typing: the body of the POU follows the editor.
        view.Body.Text = PlcWinSample;
        view.Body.EmitSignal(TextEdit.SignalName.TextChanged);
        PlcWinCheck("the text of the editor is the body of the POU, and the project is changed",
            project.Main.Body == PlcWinSample && project.IsChanged);

        // The colours, through the engine: a comment that began on line 1 colours line 3 up to its end, and IO. names have their own colour.
        var line1 = view.Body.SyntaxHighlighter.GetLineSyntaxHighlighting(1);
        var line2 = view.Body.SyntaxHighlighter.GetLineSyntaxHighlighting(2);
        var line3 = view.Body.SyntaxHighlighter.GetLineSyntaxHighlighting(3);
        PlcWinCheck("line 2 is all comment (no keyword colour) because a comment began on line 1",
            PlcWinColourAt(line1, 0) == StPalette.Of(FactorySim.Core.Iec.StHighlightKind.Comment) && PlcWinColourAt(line1, 3) == StPalette.Of(FactorySim.Core.Iec.StHighlightKind.Comment));
        PlcWinCheck("line 3: the comment ends at column 6, then a number and a line comment",
            PlcWinColourAt(line2, 0) == StPalette.Of(FactorySim.Core.Iec.StHighlightKind.Comment)
            && PlcWinColourAt(line2, 6) == StPalette.Text
            && PlcWinColourAt(line2, 17) == StPalette.Of(FactorySim.Core.Iec.StHighlightKind.Number)
            && PlcWinColourAt(line2, 25) == StPalette.Of(FactorySim.Core.Iec.StHighlightKind.Comment));
        PlcWinCheck("line 4: io.bOut has the colour of IO names, TRUE the colour of numbers",
            PlcWinColourAt(line3, 0) == StPalette.Of(FactorySim.Core.Iec.StHighlightKind.IoVariable)
            && PlcWinColourAt(line3, 12) == StPalette.Of(FactorySim.Core.Iec.StHighlightKind.Number));

        // Removing the opening of the comment recolours the lines below it.
        view.Body.Text = PlcWinSample.Replace("(* start of a comment", "x := 1;", StringComparison.Ordinal);
        view.Body.EmitSignal(TextEdit.SignalName.TextChanged);
        var line1After = view.Body.SyntaxHighlighter.GetLineSyntaxHighlighting(1);
        PlcWinCheck("without the opening of the comment, IF on line 2 is a keyword again",
            PlcWinColourAt(line1After, 0) == StPalette.Of(FactorySim.Core.Iec.StHighlightKind.Keyword));

        view.Body.Text = PlcWinSample;
        view.Body.EmitSignal(TextEdit.SignalName.TextChanged);
        view.Body.SetCaretLine(1);
        view.Body.SetCaretColumn(3);
        PlcWinGo(7, 3);
    }

    /// <summary>The colour that applies at a column, from the dictionary of a line (each key starts a colour).</summary>
    private static Color PlcWinColourAt(Godot.Collections.Dictionary line, int column)
    {
        Color found = StPalette.Text;
        int best = -1;
        foreach (var key in line.Keys)
        {
            int start = key.AsInt32();
            if (start <= column && start > best)
            {
                best = start;
                found = line[key].AsGodotDictionary()["color"].AsColor();
            }
        }

        return found;
    }

    private void PlcWinEditorCaret()
    {
        PlcWindow window = Main.PlcWindowNode!;
        PlcWorkbench bench = window.Workbench;
        PlcWinCheck($"the status bar follows the cursor ('{bench.CursorText}')", bench.CursorText == FactorySim.App.Tr.T("plcwin.status.cursor", 2, 4));

        if (_screenshotPath is not null)
        {
            string path = System.IO.Path.ChangeExtension(_screenshotPath, null) + "_plcwin" + System.IO.Path.GetExtension(_screenshotPath);
            Error error = window.GetTexture().GetImage().SavePng(path);
            GD.Print($"SELFTEST screenshot {path}: {error}");
        }

        // A new scene starts with an empty PLC_PRG, in the window, too.
        Editor.NewScene();
        PlcWinCheck("a new scene starts with an empty PLC_PRG, shown in the window",
            Main.PlcProject.Main.Body.Length == 0 && ReferenceEquals(bench.Project, Main.PlcProject)
            && bench.ViewOf(Main.PlcProject.Main)!.Body.Text.Length == 0 && !Main.PlcProject.IsChanged);
        PlcWinCheck("the PLC did not start", !(Main.Link is FactorySim.Core.Plc.EmbeddedPlcLink));
        PlcWinGo(8, 3);
    }
}
