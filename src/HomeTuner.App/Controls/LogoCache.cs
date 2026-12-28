using System.Drawing.Drawing2D;

namespace HomeTuner.App.Controls;

/// <summary>Downloads channel logos on demand and holds them as small images.</summary>
internal sealed class LogoCache(HttpClient http, ImageList images)
{
    private readonly Dictionary<string, int> _indexes = [];
    private readonly SemaphoreSlim _gate = new(4);

    private bool _blankAdded;

    /// <summary>Raised on the UI thread when a logo has arrived.</summary>
    public event Action? Loaded;

    /// <summary>Returns the image index for a logo, or a blank image while it is unknown. UI thread only.</summary>
    public int IndexOf(string url)
    {
        // A list view draws the first image for "no image", so the first one must be blank.
        if (!_blankAdded)
        {
            using var blank = new Bitmap(images.ImageSize.Width, images.ImageSize.Height);
            images.Images.Add(blank);
            _ = images.Handle;
            _blankAdded = true;
        }
        if (url.Length == 0) return 0;
        if (_indexes.TryGetValue(url, out var index)) return index;
        _indexes[url] = 0;
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "http" or "https")
            _ = LoadAsync(url, uri);
        return 0;
    }

    private async Task LoadAsync(string url, Uri uri)
    {
        await _gate.WaitAsync();
        try
        {
            using var response = await http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead);
            response.EnsureSuccessStatusCode();
            await response.Content.LoadIntoBufferAsync(1024 * 1024);
            using var stream = await response.Content.ReadAsStreamAsync();
            using var source = Image.FromStream(stream);
            var size = images.ImageSize;
            using var small = new Bitmap(size.Width, size.Height);
            using (var g = Graphics.FromImage(small))
            {
                g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                var scale = Math.Min((float)size.Width / source.Width, (float)size.Height / source.Height);
                var (w, h) = (source.Width * scale, source.Height * scale);
                g.DrawImage(source, (size.Width - w) / 2, (size.Height - h) / 2, w, h);
            }
            images.Images.Add(small); // ImageList takes its own copy when the handle exists
            _ = images.Handle;
            _indexes[url] = images.Images.Count - 1;
            Loaded?.Invoke();
        }
        catch (Exception)
        {
            // A missing or unreadable logo (SVG, for one) is not worth reporting.
        }
        finally
        {
            _gate.Release();
        }
    }
}
