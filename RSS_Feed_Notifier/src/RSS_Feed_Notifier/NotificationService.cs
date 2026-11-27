using System.Collections.Concurrent;
using System.Drawing;
using Microsoft.Toolkit.Uwp.Notifications;
using Microsoft.Win32;

namespace RSSFeedNotifier;

public sealed class NotificationService
{
    private readonly NotifyIcon _notifyIcon;
    private readonly Control _uiDispatcher;
    private readonly HttpClient _http = new() { Timeout = TimeSpan.FromSeconds(10) };
    private static readonly ConcurrentDictionary<string, Action> ActivationActions = new();
    private static bool _activationHandlerRegistered;

    public NotificationService(NotifyIcon notifyIcon, Control uiDispatcher)
    {
        _notifyIcon = notifyIcon;
        _uiDispatcher = uiDispatcher;
        if (!_activationHandlerRegistered)
        {
            _activationHandlerRegistered = true;
            ToastNotificationManagerCompat.OnActivated += args =>
            {
                var parsed = ToastArguments.Parse(args.Argument);
                if (parsed.TryGetValue("notificationId", out var id)
                    && ActivationActions.TryRemove(id, out var action))
                {
                    if (_uiDispatcher.IsDisposed || !_uiDispatcher.IsHandleCreated) return;
                    try
                    {
                        if (_uiDispatcher.InvokeRequired)
                            _uiDispatcher.BeginInvoke(action);
                        else
                            action();
                    }
                    catch (InvalidOperationException) { }
                }
            };
        }
    }

    public async Task ShowAsync(string title, string text, int timeoutMilliseconds = 5000,
        ToolTipIcon icon = ToolTipIcon.Info, string? link = null, Action? onClicked = null,
        string? imageUrl = null, bool useApplicationIconAsImage = false)
    {
        // Windows toast notifications remain in Notification Center after their on-screen banner disappears.
        var notificationId = Guid.NewGuid().ToString("N");
        if (onClicked is not null)
            ActivationActions[notificationId] = onClicked;
        try
        {
            var builder = new ToastContentBuilder()
                .AddArgument("notificationId", notificationId)
                .AddText(title)
                .AddText(text);
            var imageUri = await CreateScaledNotificationImageAsync(imageUrl);
            if (imageUri is null && useApplicationIconAsImage)
            {
                var iconPath = Path.Combine(AppContext.BaseDirectory, "Assets", "RSSFeedNotifier.png");
                if (File.Exists(iconPath))
                    imageUri = new Uri(iconPath);
            }
            if (imageUri is not null)
                builder.AddInlineImage(imageUri);
            builder.Show(_ => { });
        }
        catch
        {
            // Keep a visible fallback for systems where toast activation/registration is unavailable.
            _notifyIcon.BalloonTipTitle = title;
            _notifyIcon.BalloonTipText = text.Length <= 255 ? text : text[..255] + "…";
            _notifyIcon.BalloonTipIcon = icon;
            _notifyIcon.ShowBalloonTip(Math.Clamp(timeoutMilliseconds, 1000, 30000));
        }
    }

    private async Task<Uri?> CreateScaledNotificationImageAsync(string? imageUrl)
    {
        if (!Uri.TryCreate(imageUrl, UriKind.Absolute, out var uri)
            || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            return null;

        try
        {
            await using var stream = await _http.GetStreamAsync(uri);
            using var source = new Bitmap(stream);
            var (width, height) = GetScaledImageSize(source.Width, source.Height);
            using var scaled = new Bitmap(width, height, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var graphics = Graphics.FromImage(scaled))
            {
                graphics.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.HighQualityBicubic;
                graphics.DrawImage(source, 0, 0, width, height);
            }

            var folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "RSSFeedNotifier", "NotificationImages");
            Directory.CreateDirectory(folder);
            var path = Path.Combine(folder, $"{Guid.NewGuid():N}.png");
            scaled.Save(path, System.Drawing.Imaging.ImageFormat.Png);
            return new Uri(path);
        }
        catch { return null; }
    }

    public static (int Width, int Height) GetScaledImageSize(int sourceWidth, int sourceHeight)
    {
        if (sourceWidth <= 0 || sourceHeight <= 0) return (0, 0);
        var longestSide = Math.Max(sourceWidth, sourceHeight);
        var scale = longestSide > 80 ? 80d / longestSide : 1d;
        return (Math.Max(1, (int)Math.Round(sourceWidth * scale)),
            Math.Max(1, (int)Math.Round(sourceHeight * scale)));
    }

    public void SetStartup(bool enabled)
    {
        using var key = Registry.CurrentUser.OpenSubKey("SOFTWARE\\Microsoft\\Windows\\CurrentVersion\\Run", true)
            ?? throw new InvalidOperationException("Could not open the Windows startup registry key.");
        var applicationName = "RSSFeedNotifier";
        if (enabled)
            key.SetValue(applicationName, Application.ExecutablePath);
        else
            key.DeleteValue(applicationName, false);
    }
}
