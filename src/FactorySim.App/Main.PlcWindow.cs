using System.Collections.Generic;
using FactorySim.App.Ui.Plc;
using FactorySim.Core;
using FactorySim.Core.Iec;
using FactorySim.Core.Scenes;
using FactorySim.Core.Tags;
using FactorySim.Core.Plc;
using FactorySim.Core.Settings;
using Godot;
using static FactorySim.App.Tr;

namespace FactorySim.App;

/// <summary>Plan 61: the programming window of the built-in PLC, its place and whether it is open.</summary>
public partial class Main
{
    private PlcWindow? _plcWindow;
    private bool _plcEmbedded;
    private PlcWindowState? _plcPlace;
    private PlcProject _plcProject = new();
    private readonly PlcSession _plcSession;
    private readonly IPlcHost _plcHost;

    /// <summary>The program of the built-in PLC, in memory. A new scene starts with an empty <c>PLC_PRG</c>.</summary>
    public PlcProject PlcProject => _plcProject;

    /// <summary>Starts a new, empty program (a new scene, or another scene that was opened) and shows it in the window.</summary>
    public void ResetPlcProject()
    {
        ForgetPlcRun();                              // plan 65: a scene change keeps our own program running; another scene must not inherit it
        _plcProject = new PlcProject();
        _plcSession.Bind(_plcProject);
        _plcWindow?.Workbench.Bind(_plcProject);
    }

    /// <summary>The I/O variables of the scene as symbols for the compiler, and the messages about variables that cannot be used (plan 63).</summary>
    public (IReadOnlyList<ExternalSymbol> Symbols, IReadOnlyList<IecDiagnostic> Diagnostics) PlcIoSource()
    {
        var diagnostics = new List<IecDiagnostic>();
        IReadOnlyList<ExternalSymbol> symbols = IoVariables.ToSymbols(PlcIoVariables(), diagnostics);
        return (symbols, diagnostics);
    }

    /// <summary>The I/O variables of the scene as the tags are now (plan 65): what the programming window compares with the I/O of the last load.</summary>
    public IReadOnlyList<IoVariable> PlcIoVariables() => IoVariables.Build(IoList.Build(_scene, _catalog, _tagMap.Entries));

    /// <summary>The programming window, or null while it has never been opened.</summary>
    public PlcWindow? PlcWindowNode => _plcWindow;

    /// <summary>True when the window is a floating window inside the main window (the choice, not what the system made of it).</summary>
    public bool PlcWindowEmbeddedChoice => _plcEmbedded;

    /// <summary>
    /// Opens the programming window, or brings it forward when it is open already (the button <em>PLC-programma</em> in the toolbar
    /// and the third row of the PLC window, plan 70). The PLC is never started by this.
    /// </summary>
    public PlcWindow OpenPlcWindow()
    {
        if (_plcWindow is null)
        {
            _plcWindow = new PlcWindow(_plcEmbedded) { Title = PlcWindowTitle() };
            _plcWindow.CloseRequested += ClosePlcWindow;     // the × of the window: keep the place, then hide
            _plcWindow.Workbench.IoSource = PlcIoSource;
            _plcWindow.Workbench.SaveHandler = SaveFromPlcWindow;
            _plcWindow.Workbench.Files = PlcFilesHost;           // plan 69: another program file, ST files and the examples
            _plcWindow.Workbench.Host = _plcHost;
            _plcWindow.Workbench.Bind(_plcProject);
            _plcWindow.Workbench.SetEmbedded(_plcEmbedded);
            _plcWindow.Workbench.EmbeddedChosen += SetPlcWindowEmbedded;
            AddChild(_plcWindow);
        }

        if (_plcWindow.Visible)
        {
            _plcWindow.MoveToForeground();
        }
        else
        {
            ShowPlcWindow(_plcWindow);
        }

        return _plcWindow;
    }

    /// <summary>Hides the programming window (what its close button does); the PLC keeps running.</summary>
    public void ClosePlcWindow()
    {
        if (_plcWindow is { Visible: true } window)
        {
            _plcPlace = window.Capture(_plcEmbedded, PlcScreenOf(window)) with { Open = false };
            window.Hide();
        }
    }

    /// <summary>
    /// Changes between a window of the operating system and a floating window in the main window: hide, change,
    /// show again on the same place.
    /// </summary>
    public void SetPlcWindowEmbedded(bool embedded)
    {
        if (_plcEmbedded == embedded)
        {
            return;
        }

        _plcEmbedded = embedded;
        _plcWindow?.Workbench.SetEmbedded(embedded);
        if (_plcWindow is not { } window)
        {
            return;
        }

        bool wasOpen = window.Visible;
        if (wasOpen)
        {
            window.Hide();
        }

        window.ForceNative = !embedded;
        if (wasOpen)
        {
            ShowPlcWindow(window);
        }
    }

    private string PlcWindowTitle() => T("plc.window.title", _scene.Name);

    private void UpdatePlcWindowTitle()
    {
        if (_plcWindow is not null)
        {
            _plcWindow.Title = PlcWindowTitle();
        }
    }

    private void ShowPlcWindow(PlcWindow window)
    {
        PixelRect rect = PlcWindowRect();
        if (Headless)
        {
            // The window of a headless run is tiny (64 × 64): centring it would put it at a negative place, which Godot reports as an error.
            window.Popup(new Rect2I(0, 0, rect.Width, rect.Height));
        }
        else if (_plcEmbedded)
        {
            window.PopupCentered(new Vector2I(rect.Width, rect.Height));
        }
        else
        {
            window.Popup(new Rect2I(rect.X, rect.Y, rect.Width, rect.Height));
        }
    }

    /// <summary>Where the window goes: the saved place when it is still on a screen, otherwise the first place.</summary>
    private PixelRect PlcWindowRect()
    {
        PixelRect saved = _plcPlace is { } place
            ? new PixelRect(place.X, place.Y, place.Width, place.Height)
            : new PixelRect(0, 0, WindowPlacement.PlcWidth, WindowPlacement.PlcHeight);
        if (Headless || _plcEmbedded)
        {
            return saved;
        }

        var screens = new List<PixelRect>();
        for (int i = 0; i < DisplayServer.GetScreenCount(); i++)
        {
            Vector2I at = DisplayServer.ScreenGetPosition(i);
            Vector2I size = DisplayServer.ScreenGetSize(i);
            screens.Add(new PixelRect(at.X, at.Y, size.X, size.Y));
        }

        int current = DisplayServer.WindowGetCurrentScreen();
        if (_plcPlace is null)
        {
            return WindowPlacement.FirstPlace(screens, current);
        }

        Vector2I mainAt = DisplayServer.ScreenGetPosition(current);
        Vector2I mainSize = DisplayServer.ScreenGetSize(current);
        return WindowPlacement.Fit(saved, screens, new PixelRect(mainAt.X, mainAt.Y, mainSize.X, mainSize.Y));
    }

    private static int PlcScreenOf(Window window) => Headless || window.IsEmbedded() ? 0 : Mathf.Max(window.CurrentScreen, 0);

    /// <summary>The place of the programming window for the settings; null when it was never opened.</summary>
    private PlcWindowState? CapturePlcWindow()
    {
        if (_plcWindow is not { } window)
        {
            return _plcPlace;
        }

        if (window.Visible)
        {
            return window.Capture(_plcEmbedded, PlcScreenOf(window));
        }

        return (_plcPlace ?? window.Capture(_plcEmbedded, 0)) with { Open = false, Embedded = _plcEmbedded };
    }

    /// <summary>Takes the saved place and choice, and opens the window when it was open when the app closed (the PLC does not start).</summary>
    private void RestorePlcWindow(PlcWindowState? state)
    {
        _plcPlace = state;
        _plcEmbedded = state?.Embedded ?? false;
        if (state is { Open: true })
        {
            OpenPlcWindow();
        }
    }
}
