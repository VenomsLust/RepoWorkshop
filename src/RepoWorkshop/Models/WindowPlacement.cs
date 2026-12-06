namespace RepoWorkshop.Models;

/// <summary>Where the main window was and how big it was, restored at the next start.</summary>
public sealed class WindowPlacement {
    /// <summary>Left edge of the normal (not maximized) window, in screen pixels.</summary>
    public int X { get; set; }

    /// <summary>Top edge of the normal window, in screen pixels.</summary>
    public int Y { get; set; }

    /// <summary>Width of the normal window's client area, in device-independent pixels.</summary>
    public double Width { get; set; }

    /// <summary>Height of the normal window's client area, in device-independent pixels.</summary>
    public double Height { get; set; }

    /// <summary>Whether the window was maximized.</summary>
    public bool IsMaximized { get; set; }
}
