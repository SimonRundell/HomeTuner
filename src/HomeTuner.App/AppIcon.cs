namespace HomeTuner.App;

/// <summary>The HomeTuner.ico file built into the program.</summary>
internal static class AppIcon
{
    /// <summary>Icon for window title bars and the taskbar.</summary>
    public static Icon Window { get; } = Load(32);

    /// <summary>A new large picture of the icon. The caller owns it.</summary>
    public static Bitmap LargeImage()
    {
        using var icon = Load(256);
        return icon.ToBitmap();
    }

    private static Icon Load(int side)
    {
        using var stream = typeof(AppIcon).Assembly.GetManifestResourceStream("HomeTuner.ico")!;
        return new Icon(stream, side, side);
    }
}
