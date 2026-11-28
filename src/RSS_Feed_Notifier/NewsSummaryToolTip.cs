using System.Drawing.Drawing2D;
using System.Net.Http;
using System.Windows.Forms;

namespace RSSFeedNotifier;

internal sealed class NewsSummaryToolTip : IDisposable
{
    private const int TextWidth = NewsForm.TooltipTextWidth;
    private const int ImageSize = 100;
    private const int FooterSpacing = 15;
    private const int TooltipWidth = TextWidth + ImageSize + 28;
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
    private bool _hasNewsImage;
    private int _titleHeight;
    private int _publishedHeight;
    private int _bodyHeight;
    private int _feedHeight;
    private bool _disposed;

    public NewsSummaryToolTip(DataGridView owner)
    {
        _owner = owner;
        var placeholderPath = Path.Combine(AppContext.BaseDirectory, "Assets", "RSSFeedNotifier.png");
        if (File.Exists(placeholderPath))
        {
            _placeholder = new Bitmap(placeholderPath);
        }
        else
        {
            using var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            _placeholder = icon?.ToBitmap() ?? SystemIcons.Application.ToBitmap();
        }
        _toolTip.Popup += OnPopup;
        _toolTip.Draw += OnDraw;
    }

    public void Show(FetchedNewsItem item)
    {
        _imageLoad?.Cancel();
        _item = item;
        Bitmap? cached = null;
        _hasNewsImage = !string.IsNullOrWhiteSpace(item.ImageUrl)
            && _imageCache.TryGetValue(item.ImageUrl, out cached);
        _image = cached ?? _placeholder;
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
        _hasNewsImage = false;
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
                _hasNewsImage = true;
                ShowAtCursor(NewsForm.GetSummaryTooltip(item.Summary));
            }
        }
        catch (OperationCanceledException) { }
        catch { /* Missing/unavailable images use the application icon placeholder. */ }
    }

    private void OnPopup(object? sender, PopupEventArgs e)
    {
        if (_item is null) return;
        var maxContentHeight = Math.Max(ImageSize + 80, Screen.FromPoint(Cursor.Position).WorkingArea.Height - 48);
        using var titleFont = CreateTitleFont();
        const TextFormatFlags flags = TextFormatFlags.WordBreak | TextFormatFlags.NoPadding;
        var titleSize = TextRenderer.MeasureText(_item.Title, titleFont,
            new Size(TooltipWidth - 16, maxContentHeight), flags);
        _publishedHeight = TextRenderer.MeasureText(GetPublishedInfo(_item), _owner.Font,
            new Size(TooltipWidth - 16, maxContentHeight), flags).Height;
        _feedHeight = TextRenderer.MeasureText($"Feed: {_item.FeedName}", _owner.Font,
            new Size(TooltipWidth - 16, maxContentHeight), flags).Height;
        var titleLimit = Math.Max(1, maxContentHeight - ImageSize - _publishedHeight - _feedHeight - FooterSpacing - 12);
        _titleHeight = Math.Min(titleSize.Height, titleLimit);
        var summaryMaxHeight = Math.Max(1, maxContentHeight - _titleHeight - _publishedHeight - _feedHeight - FooterSpacing - 8);
        var summarySize = TextRenderer.MeasureText(NewsForm.GetSummaryTooltip(_item.Summary), _owner.Font,
            new Size(TextWidth, summaryMaxHeight), flags);
        _bodyHeight = Math.Max(ImageSize, Math.Min(summarySize.Height, summaryMaxHeight));
        e.ToolTipSize = new Size(TooltipWidth,
            _titleHeight + 4 + _publishedHeight + 4 + _bodyHeight + FooterSpacing + _feedHeight + 16);
    }

    private void OnDraw(object? sender, DrawToolTipEventArgs e)
    {
        e.DrawBackground();
        var item = _item;
        var title = item?.Title ?? string.Empty;
        using var titleFont = CreateTitleFont();
        const TextFormatFlags drawFlags = TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding;
        var y = 8;
        TextRenderer.DrawText(e.Graphics, title, titleFont,
            new Rectangle(8, y, TooltipWidth - 16, Math.Max(1, _titleHeight)), SystemColors.InfoText, drawFlags);
        y += _titleHeight + 4;
        TextRenderer.DrawText(e.Graphics, item is null ? string.Empty : GetPublishedInfo(item), _owner.Font,
            new Rectangle(8, y, TooltipWidth - 16, Math.Max(1, _publishedHeight)), SystemColors.InfoText, drawFlags);
        y += _publishedHeight + 4;

        var text = item is null ? e.ToolTipText : NewsForm.GetSummaryTooltip(item.Summary);
        var textBounds = new Rectangle(8, y, TextWidth, Math.Max(1, _bodyHeight));
        TextRenderer.DrawText(e.Graphics, text, _owner.Font, textBounds, SystemColors.InfoText, drawFlags);

        var imageBounds = new Rectangle(TextWidth + 18, y, ImageSize, ImageSize);
        var image = _image ?? _placeholder;
        var ratio = Math.Min((double)ImageSize / image.Width, (double)ImageSize / image.Height);
        var width = Math.Max(1, (int)Math.Round(image.Width * ratio));
        var height = Math.Max(1, (int)Math.Round(image.Height * ratio));
        var destination = new Rectangle(imageBounds.X + (ImageSize - width) / 2,
            imageBounds.Y, width, height);
        e.Graphics.InterpolationMode = InterpolationMode.HighQualityBicubic;
        e.Graphics.DrawImage(image, destination);
        if (_hasNewsImage)
        {
            using var imageBorder = new Pen(Color.Black, 1);
            e.Graphics.DrawRectangle(imageBorder, destination.X, destination.Y,
                Math.Max(0, destination.Width - 1), Math.Max(0, destination.Height - 1));
        }

        var feedY = y + _bodyHeight + FooterSpacing;
        var feedText = item is null ? string.Empty : $"Feed: {item.FeedName}";
        TextRenderer.DrawText(e.Graphics, feedText, _owner.Font,
            new Rectangle(8, feedY, TooltipWidth - 16, Math.Max(1, _feedHeight)), SystemColors.InfoText,
            TextFormatFlags.WordBreak | TextFormatFlags.TextBoxControl | TextFormatFlags.NoPadding);
        e.DrawBorder();
    }

    private Font CreateTitleFont() => new(_owner.Font.FontFamily, _owner.Font.Size + 2, FontStyle.Bold);

    private static string GetPublishedInfo(FetchedNewsItem item)
    {
        if (!item.Published.HasValue)
            return "Published: Unknown · Age: Unknown";

        var published = item.Published.Value;
        var age = DateTimeOffset.UtcNow - published.ToUniversalTime();
        var ageText = age < TimeSpan.Zero
            ? $"in {FormatAge(age.Duration())}"
            : FormatAge(age);
        return $"Published: {published.ToLocalTime():g} · Age: {ageText}";
    }

    private static string FormatAge(TimeSpan age)
    {
        if (age.TotalMinutes < 1) return "less than a minute";
        if (age.TotalHours < 1) return $"{(int)age.TotalMinutes} minutes";
        if (age.TotalDays < 1) return $"{(int)age.TotalHours} hours";
        return $"{(int)age.TotalDays} days";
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
