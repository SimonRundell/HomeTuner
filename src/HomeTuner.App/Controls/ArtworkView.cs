using System.Drawing.Drawing2D;

namespace HomeTuner.App.Controls;

/// <summary>Shows one picture centred on black, for streams that have no video.</summary>
internal sealed class ArtworkView : Control
{
    private const int MaxSide = 256;
    private Image? _image;

    public ArtworkView()
    {
        BackColor = Color.Black;
        DoubleBuffered = true;
        ResizeRedraw = true;
        SetStyle(ControlStyles.Selectable, false);
    }

    /// <summary>Replaces the picture. The control owns it and disposes it.</summary>
    public void SetImage(Image image)
    {
        _image?.Dispose();
        _image = image;
        Invalidate();
    }

    /// <inheritdoc />
    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_image is null) return;
        var side = Math.Min(LogicalToDeviceUnits(MaxSide), Math.Min(Width, Height) * 3 / 4);
        // Small favicons are enlarged a little, but not so far that they turn to mush.
        var scale = Math.Min(4f, (float)side / Math.Max(_image.Width, _image.Height));
        var (w, h) = (_image.Width * scale, _image.Height * scale);
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(_image, (Width - w) / 2, (Height - h) / 2, w, h);
    }

    /// <inheritdoc />
    protected override void Dispose(bool disposing)
    {
        if (disposing) _image?.Dispose();
        base.Dispose(disposing);
    }
}
