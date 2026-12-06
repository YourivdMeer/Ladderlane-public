namespace FactorySim.Core;

/// <summary>A rectangle on the desktop, in pixels.</summary>
public readonly record struct PixelRect(int X, int Y, int Width, int Height)
{
    public int Right => X + Width;

    public int Bottom => Y + Height;

    public long Area => (long)Math.Max(Width, 0) * Math.Max(Height, 0);

    /// <summary>The overlap with another rectangle; zero width and height when they do not touch.</summary>
    public PixelRect Intersect(PixelRect other)
    {
        int left = Math.Max(X, other.X);
        int top = Math.Max(Y, other.Y);
        int right = Math.Min(Right, other.Right);
        int bottom = Math.Min(Bottom, other.Bottom);
        return right <= left || bottom <= top ? new PixelRect(left, top, 0, 0) : new PixelRect(left, top, right - left, bottom - top);
    }
}

/// <summary>Puts a saved window position back on a screen that still exists.</summary>
public static class WindowPlacement
{
    /// <summary>Smallest size a window is given, in pixels.</summary>
    public const int MinSize = 200;

    /// <summary>
    /// The saved rectangle when at least half of it is on some screen; otherwise the same size, shrunk to fit
    /// the main window's screen if needed and centred on it. Without any screen the saved rectangle is returned.
    /// </summary>
    public static PixelRect Fit(PixelRect saved, IReadOnlyList<PixelRect> screens, PixelRect mainScreen)
    {
        if (screens.Count == 0)
        {
            return saved;
        }

        long visible = screens.Sum(screen => saved.Intersect(screen).Area);
        if (saved.Area > 0 && visible * 2 >= saved.Area)
        {
            return saved;
        }

        int width = Math.Clamp(saved.Width, Math.Min(MinSize, mainScreen.Width), mainScreen.Width);
        int height = Math.Clamp(saved.Height, Math.Min(MinSize, mainScreen.Height), mainScreen.Height);
        return new PixelRect(mainScreen.X + (mainScreen.Width - width) / 2, mainScreen.Y + (mainScreen.Height - height) / 2, width, height);
    }

    /// <summary>Size the programming window is given the first time, in pixels.</summary>
    public const int PlcWidth = 1100;

    /// <inheritdoc cref="PlcWidth"/>
    public const int PlcHeight = 760;

    /// <summary>
    /// Where the programming window goes when nothing was saved: centred on the first screen other than the main
    /// window's when there is one, otherwise the right half of the main window's screen. A bad index counts as the
    /// first screen; without any screen a default rectangle at the origin is returned.
    /// </summary>
    public static PixelRect FirstPlace(IReadOnlyList<PixelRect> screens, int mainScreenIndex)
    {
        if (screens.Count == 0)
        {
            return new PixelRect(0, 0, PlcWidth, PlcHeight);
        }

        int main = mainScreenIndex >= 0 && mainScreenIndex < screens.Count ? mainScreenIndex : 0;
        for (int i = 0; i < screens.Count; i++)
        {
            if (i == main)
            {
                continue;
            }

            PixelRect other = screens[i];
            int width = Math.Min(PlcWidth, other.Width);
            int height = Math.Min(PlcHeight, other.Height);
            return new PixelRect(other.X + (other.Width - width) / 2, other.Y + (other.Height - height) / 2, width, height);
        }

        PixelRect screen = screens[main];
        return new PixelRect(screen.X + screen.Width / 2, screen.Y, screen.Width - screen.Width / 2, screen.Height);
    }
}
