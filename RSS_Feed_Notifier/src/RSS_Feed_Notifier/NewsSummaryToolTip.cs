using System.Drawing.Drawing2D;
using System.Net.Http;
using System.Windows.Forms;

namespace RSSFeedNotifier;

internal sealed class NewsSummaryToolTip : IDisposable
{
    private const int TextWidth = 100;
    private const int ImageSize = 100;
    private readonly DataGridView _owner;
    private readonly ToolTip _toolTip = new()
    {
        OwnerDraw = true,
        AutomaticDelay = 350,
        InitialDelay = 350,
        ReshowDelay = 100
    };
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(8) };
    private readonly Dictionary<string, Bitmap> _imageCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly Bitmap _placeholder;
    private CancellationTokenSource? _imageLoad;
    private FetchedNewsItem? _item;
    private Bitmap? _image;
    private bool _disposed;

    public NewsSummaryToolTip(DataGridView owner)
    {
        _owner = owner;
        using var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        _placeholder = icon?.ToBitmap() ?? SystemIcons.Application.ToBitmap();
        _toolTip.Popup += OnPopup;
        _toolTip.Draw += OnDraw;
    }

    public void Show(FetchedNewsItem item)
    {
        _imageLoad?.Cancel();
        _item = item;
        _image = !string.IsNullOrWhiteSpace(item.ImageUrl)
            && _imageCache.TryGetValue(item.ImageUrl, out var cached) ? cached : _placeholder;
        var text = NewsForm.GetSummaryTooltip(item.Summary);
        _toolTip.SetToolTip(_owner, text);
        ShowAtCursor(text);

        if (!string.IsNullOrWhiteSpace(item.ImageUrl) && !_imageCache.ContainsKey(item.ImageUrl))
        {
            _imageLoad?.Dispose();
            _imageLoad = new CancellationTokenSource();
            _ = LoadImageAsync(item, item.ImageUrl, _imageLoad.Token);
        }
    }

    public void Hide()
    {
        _imageLoad?.Cancel();
        _item = null;
        _toolTip.Hide(_owner);
        _toolTip.SetToolTip(_owner, null);
    }

    private async Task LoadImageAsync(FetchedNewsItem item, string imageUrl, CancellationToken cancellationToken)
    {
        if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return;

        try
        {
            using var response = await _http.GetAsync(uri, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
            response.EnsureSuccessStatusCode();
            if (response.Content.Headers.ContentLength is > 5_000_000)
                return;
            await using var stream = await response.Content.ReadAsStreamAsync(cancellationToken);
            using var source = Image.FromStream(stream);
            var scaled = ScaleImage(source);
            if (_disposed || cancellationToken.IsCancellationRequested)
            {
                scaled.Dispose();
                return;
            }

            _imageCache[imageUrl] = scaled;
            if (ReferenceEquals(_item, item))
            {
                _image = scaled;
                ShowAtCursor(NewsForm.GetSummaryTooltip(item.Summary));
            }
        }
        catch (OperationCanceledException) { }
        catch { /* Missing/unavailable images use the application icon placeholder. */ }
    }

    private void OnPopup(object? sender, PopupEventArgs e)
    {
        if (_item is null) return;
        var text = NewsForm.GetSummaryTooltip(_item.Summary);
        var maxHeight = Math.Max(100, Screen.FromPoint(Cursor.Position).WorkingArea.Height - 32);
        var measured = TextRenderer.MeasureText(text, _owner.Font, new Size(TextWidth, maxHeight),
            TextFormatFlags.WordBreak | TextFormatFlags.NoPadding);
        e.ToolTipSize = new Size(TextWidth + ImageSize + 28,
            Math.Max(ImageSize, Math.Min(measured.Height, maxHeight)) + 16);
    }

    private void OnDraw(object? sender, DrawToolTipEventArgs e)
    {
        e.DrawBackground();
        var text = _item is null ? e.ToolTipText : NewsForm.GetSummaryTooltip(_item.Summary);
        var textBounds = new Rectangle(8, 8, TextWidth, Math.Max(1, e.Bounds.Height - 16));
        TextRenderer.DrawText(e.Graphics, text, _owner.Font, textBounds, SystemColors.InfoText,
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding);

        var imageBounds = new Rectangle(TextWidth + 18, 8, ImageSize, ImageSize);
        var image = _image ?? _placeholder;
        var ratio = Math.Min((double)ImageSize / image.Width, (double)ImageSize / image.Height);
        var width = Math.Max(1, (int)Math.Round(image.Width * ratio));
        var height = Math.Max(1, (int)Math.Round(image.Height * ratio));
        var destination = new Rectangle(imageBounds.X + (ImageSize - width) / 2,
            imageBounds.Y + (ImageSize - height) / 2, width, height);
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(image, destination);
        e.DrawBorder();
    }

    private static Bitmap ScaleImage(Image source)
    {
        var scale = Math.Min(1d, (double)ImageSize / Math.Max(source.Width, source.Height));
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        var result = new Bitmap(width, height);
        using var graphics = Graphics.FromImage(result);
        graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        graphics.DrawImage(source, 0, 0, width, height);
        return result;
    }

    private void ShowAtCursor(string text)
    {
        if (_disposed || !_owner.IsHandleCreated || !_owner.Visible) return;
        var cursor = _owner.PointToClient(Cursor.Position);
        _toolTip.Show(text, _owner, cursor.X + 18, cursor.Y + 18, 60_000);
    }

    public void Dispose()
    {
        _disposed = true;
        _imageLoad?.Cancel();
        _imageLoad?.Dispose();
        _http.Dispose();
        _toolTip.Dispose();
        _placeholder.Dispose();
        foreach (var image in _imageCache.Values)
            image.Dispose();
        _imageCache.Clear();
    }
}
