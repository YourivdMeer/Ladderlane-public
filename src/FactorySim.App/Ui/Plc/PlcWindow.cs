using FactorySim.Core;
using FactorySim.Core.Settings;
using Godot;

namespace FactorySim.App.Ui.Plc;

/// <summary>
/// Plan 61: the programming window of the built-in PLC, a window of its own next to the main window (a real window of
/// the operating system, so it can stand on a second screen), or, when asked, a floating window inside the main window.
/// Closing hides it (<see cref="Main.ClosePlcWindow"/> answers <see cref="Window.CloseRequested"/>, so the place is kept); the PLC keeps running. Keys typed here never reach the main window: the viewport of this
/// window has its own input.
/// </summary>
public partial class PlcWindow : Window
{
    /// <summary>The content of the window.</summary>
    public PlcWorkbench Workbench { get; } = new();

    /// <param name="embedded">True for a floating window inside the main window; false for a window of the operating system.</param>
    public PlcWindow(bool embedded)
    {
        Name = "PlcWindow";
        ProcessMode = ProcessModeEnum.Always;
        Visible = false;                 // ForceNative cannot change on a visible window
        ForceNative = !embedded;
        GuiEmbedSubwindows = true;       // menus and dialogs of this window stay inside it
        Exclusive = false;
        Transient = false;
        MinSize = new Vector2I(480, 320);
        Size = new Vector2I(WindowPlacement.PlcWidth, WindowPlacement.PlcHeight);
        AddChild(Workbench);
    }

    /// <summary>The place and size now, and whether it is open, for the settings.</summary>
    public PlcWindowState Capture(bool embedded, int screen) =>
        new(Visible, embedded, screen, Position.X, Position.Y, Size.X, Size.Y);
}
