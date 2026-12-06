namespace FactorySim.Core.Settings;

/// <summary>
/// The programming window of the built-in PLC (plan 61): whether it was open when the app closed, whether it is
/// its own window or floats inside the main window, and where it is, in pixels on the desktop. The screen index is
/// kept for information; placing a window back goes by its rectangle (<see cref="WindowPlacement.Fit"/>).
/// </summary>
public sealed record PlcWindowState(bool Open, bool Embedded, int ScreenIndex, int X, int Y, int Width, int Height);
