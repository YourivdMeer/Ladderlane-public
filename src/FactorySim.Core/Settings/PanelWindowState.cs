namespace FactorySim.Core.Settings;

/// <summary>
/// The detached operator panel (plan 42): whether it was in its own window when the app closed, and where that
/// window is, in pixels on the desktop.
/// </summary>
public sealed record PanelWindowState(bool Detached, int X, int Y, int Width, int Height);
