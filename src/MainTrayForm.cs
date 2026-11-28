namespace RSSFeedNotifier;

public sealed class MainTrayForm : Form
{
    private readonly ConfigurationManager _configurationManager = new();
    private readonly RSSFeedParser _parser = new();
    private readonly NotifyIcon _trayIcon;
    private readonly Icon? _applicationIcon;
    private readonly System.Windows.Forms.Timer _timer = new();
    private readonly NotificationService _notifications;
    private AppConfiguration _configuration;
    private readonly List<FetchedNewsItem> _fetchedNews = new();
    private NewsForm? _newsForm;
    private bool _fetching;
    private bool _showNewsInProgress;
    private bool _suppressNotificationsForInitialFetch = true;
    private Task _activeFetch = Task.CompletedTask;

    public MainTrayForm()
    {
        ShowInTaskbar = false;
        WindowState = FormWindowState.Minimized;
        Opacity = 0;

        _configuration = _configurationManager.Load();
        _configuration.HiddenNewsUrls ??= new List<string>();
        _configuration.ReadNewsUrls ??= new List<string>();
        _configuration.FavoriteNewsUrls ??= new List<string>();
        _applicationIcon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        Icon = _applicationIcon ?? SystemIcons.Application;
        _trayIcon = new NotifyIcon
        {
            Icon = _applicationIcon ?? SystemIcons.Application,
            Text = "RSS Feed Notifier",
            Visible = true,
            ContextMenuStrip = CreateContextMenu()
        };
        _notifications = new NotificationService(_trayIcon, this);
        _trayIcon.DoubleClick += async (_, _) => await ShowNewsAsync();

        _timer.Tick += async (_, _) => await FetchFeedsAsync();
        ConfigureTimer();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        Visible = false;
        Hide();
        // Fetch immediately on every application start, before the periodic timer is used.
        _ = FetchFeedsAsync();
    }

    private ContextMenuStrip CreateContextMenu()
    {
        var menu = new ContextMenuStrip();
        menu.Items.Add("News", null, async (_, _) => await ShowNewsAsync());
        menu.Items.Add("Feeds", null, (_, _) => ShowFeeds());
        menu.Items.Add("Settings", null, (_, _) => ShowSettings());
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Check now", null, async (_, _) => await FetchFeedsAsync());
        menu.Items.Add("Exit", null, (_, _) => Close());
        return menu;
    }

    private void ConfigureTimer()
    {
        var minutes = Math.Clamp(_configuration.PollIntervalMinutes, 1, 1440);
        _timer.Interval = minutes * 60 * 1000;
        _timer.Enabled = true;
    }

    private void ReloadConfiguration()
    {
        _configuration = _configurationManager.Load();
        _configuration.HiddenNewsUrls ??= new List<string>();
        _configuration.ReadNewsUrls ??= new List<string>();
        _configuration.FavoriteNewsUrls ??= new List<string>();
        ConfigureTimer();
    }

    private async Task ShowNewsAsync()
    {
        if (_showNewsInProgress)
        {
            ActivateNewsWindow();
            return;
        }

        _showNewsInProgress = true;
        try
        {
            await FetchFeedsAsync();
            AutoHideExpiredNews();
            PermanentlyHideExpiredNews();
            if (_newsForm is not null && !_newsForm.IsDisposed)
            {
                _newsForm.RefreshGrid();
                ActivateNewsWindow();
                return;
            }

            var form = new NewsForm(
                _fetchedNews,
                _configuration.AutoHideNewsAfterMinutes,
                HideNewsUrl,
                _configurationManager,
                _configuration,
                FetchFeedsAsync,
                SetNewsFavorite);
            _newsForm = form;
            form.FormClosed += (_, _) =>
            {
                if (ReferenceEquals(_newsForm, form))
                    _newsForm = null;
            };
            form.Show(this);
        }
        finally { _showNewsInProgress = false; }
    }

    private void ActivateNewsWindow()
    {
        if (_newsForm is null || _newsForm.IsDisposed) return;
        if (_newsForm.WindowState == FormWindowState.Minimized)
            _newsForm.WindowState = FormWindowState.Normal;
        _newsForm.Show();
        _newsForm.Activate();
        _newsForm.BringToFront();
    }

    private void ShowFeeds()
    {
        using var form = new FeedsForm(_configurationManager, _configuration);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            ReloadConfiguration();
            _ = FetchFeedsAsync();
        }
    }

    private void ShowSettings()
    {
        using var form = new SettingsForm(_configurationManager, _configuration);
        if (form.ShowDialog(this) == DialogResult.OK)
        {
            ReloadConfiguration();
            if (_newsForm is not null && !_newsForm.IsDisposed)
                _newsForm.SetPreviewTooltipDelay(_configuration.PreviewTooltipDelayMilliseconds);
            try { _notifications.SetStartup(_configuration.StartOnWindowsStartup); }
            catch (Exception ex) { MessageBox.Show(this, ex.Message, "Startup setting", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
        }
    }

    private Task FetchFeedsAsync()
    {
        if (_fetching) return _activeFetch;
        _fetching = true;
        _activeFetch = FetchFeedsCoreAsync();
        return _activeFetch;
    }

    private async Task FetchFeedsCoreAsync()
    {
        try
        {
            var changed = false;
            var suppressNotifications = _suppressNotificationsForInitialFetch;
            var newItems = new List<(string FeedName, FetchedNewsItem Item)>();
            foreach (var feed in _configuration.Feeds.Where(f => f.Enabled).ToList())
            {
                try
                {
                    var items = await _parser.ParseAsync(feed.Url);
                    if (items.Count == 0) continue;

                    var feedName = feed.Name.Length > 0 ? feed.Name : "RSS Feed";
                    foreach (var item in items)
                    {
                        var normalizedLink = item.Link?.Trim();
                        var isHidden = !string.IsNullOrWhiteSpace(normalizedLink)
                            && _configuration.HiddenNewsUrls.Contains(normalizedLink, StringComparer.OrdinalIgnoreCase);
                        var isRead = isHidden || (!string.IsNullOrWhiteSpace(normalizedLink)
                            && _configuration.ReadNewsUrls.Contains(normalizedLink, StringComparer.OrdinalIgnoreCase));
                        if (isHidden && !string.IsNullOrWhiteSpace(normalizedLink)
                            && !_configuration.ReadNewsUrls.Contains(normalizedLink, StringComparer.OrdinalIgnoreCase))
                            _configuration.ReadNewsUrls.Add(normalizedLink);

                        _fetchedNews.RemoveAll(existing =>
                            !string.IsNullOrWhiteSpace(normalizedLink)
                            && string.Equals(existing.Link?.Trim(), normalizedLink, StringComparison.OrdinalIgnoreCase));
                        _fetchedNews.Insert(0, new FetchedNewsItem
                        {
                            FeedName = feedName,
                            FeedKey = feed.Url,
                            Title = item.Title,
                            Summary = item.Summary,
                            Link = item.Link,
                            Published = item.Published,
                            ImageUrl = item.ImageUrl,
                            IsRead = isRead,
                            IsHidden = isHidden,
                            IsFavorite = !string.IsNullOrWhiteSpace(normalizedLink)
                                && _configuration.FavoriteNewsUrls.Contains(normalizedLink, StringComparer.OrdinalIgnoreCase)
                        });
                    }
                    AutoHideExpiredNews();
                    PermanentlyHideExpiredNews();
                    if (_fetchedNews.Count > 500)
                        _fetchedNews.RemoveRange(500, _fetchedNews.Count - 500);

                    if (string.IsNullOrEmpty(feed.LastSeenId))
                    {
                        // Establish a baseline on startup/new-feed fetch without notifying about backlog.
                        feed.LastSeenId = items[0].Id;
                    }
                    else
                    {
                        var previousIndex = items.ToList().FindIndex(item => item.Id == feed.LastSeenId);
                        var count = previousIndex >= 0 ? previousIndex : 1;
                        if (count > 0)
                            feed.LastNewItemsUpdateUtc = DateTimeOffset.UtcNow;
                        var itemsToNotify = suppressNotifications || !feed.ShowInNotifications
                            ? Enumerable.Empty<FeedItem>()
                            : items.Take(count);
                        foreach (var item in itemsToNotify)
                        {
                            var row = _fetchedNews.FirstOrDefault(news =>
                                !string.IsNullOrWhiteSpace(item.Link)
                                    ? string.Equals(news.Link?.Trim(), item.Link.Trim(), StringComparison.OrdinalIgnoreCase)
                                    : string.Equals(news.FeedKey, feed.Url, StringComparison.OrdinalIgnoreCase)
                                        && string.Equals(news.Title, item.Title, StringComparison.Ordinal));
                            if (row is not null)
                                newItems.Add((feedName, row));
                        }
                        feed.LastSeenId = items[0].Id;
                    }
                    changed = true;
                }
                catch (Exception ex)
                {
                    if (!suppressNotifications)
                        _ = _notifications.ShowAsync(feed.Name.Length > 0 ? feed.Name : "RSS Feed", $"Could not update: {ex.Message}", _configuration.NotificationTimeoutMilliseconds, ToolTipIcon.Error);
                }
            }
            if (changed) _configurationManager.Save(_configuration);

            var uniqueNewItems = newItems
                .GroupBy(entry => string.IsNullOrWhiteSpace(entry.Item.Link)
                    ? $"{entry.FeedName}:{entry.Item.Title}"
                    : entry.Item.Link.Trim(), StringComparer.OrdinalIgnoreCase)
                .Select(group => group.First())
                .ToList();
            if (uniqueNewItems.Count == 1)
            {
                var entry = uniqueNewItems[0];
                _ = _notifications.ShowAsync(entry.FeedName, entry.Item.Title,
                    _configuration.NotificationTimeoutMilliseconds, ToolTipIcon.Info, entry.Item.Link,
                    () => MarkNotificationNewsReadAndOpen(entry.Item.Link), entry.Item.ImageUrl);
            }
            else if (uniqueNewItems.Count > 1)
            {
                _ = _notifications.ShowAsync("RSS Feed Notifier",
                    $"You have {uniqueNewItems.Count} new news items. Select to view them.",
                    _configuration.NotificationTimeoutMilliseconds, ToolTipIcon.Info,
                    onClicked: () => _ = ShowNewsAsync(), useApplicationIconAsImage: true);
            }
        }
        finally
        {
            _suppressNotificationsForInitialFetch = false;
            _fetching = false;
        }
    }

    private void MarkNotificationNewsReadAndOpen(string? link)
    {
        if (string.IsNullOrWhiteSpace(link)) return;
        var normalized = link.Trim();

        if (!_configuration.ReadNewsUrls.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            _configuration.ReadNewsUrls.Add(normalized);
        if (!_configuration.HiddenNewsUrls.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            _configuration.HiddenNewsUrls.Add(normalized);
        _configurationManager.Save(_configuration);

        foreach (var item in _fetchedNews)
        {
            if (string.Equals(item.Link?.Trim(), normalized, StringComparison.OrdinalIgnoreCase))
            {
                item.IsRead = true;
                item.IsHidden = true;
            }
        }
        if (_newsForm is not null && !_newsForm.IsDisposed)
            _newsForm.RefreshGrid();

        NewsForm.OpenLink(normalized);
    }

    private void SetNewsFavorite(string? link, bool favorite)
    {
        if (string.IsNullOrWhiteSpace(link)) return;
        var normalized = link.Trim();
        _configuration.FavoriteNewsUrls ??= new List<string>();
        if (favorite)
        {
            if (!_configuration.FavoriteNewsUrls.Contains(normalized, StringComparer.OrdinalIgnoreCase))
                _configuration.FavoriteNewsUrls.Add(normalized);
        }
        else
        {
            _configuration.FavoriteNewsUrls.RemoveAll(url =>
                string.Equals(url.Trim(), normalized, StringComparison.OrdinalIgnoreCase));
        }
        _configurationManager.Save(_configuration);
        foreach (var item in _fetchedNews.Where(item =>
            string.Equals(item.Link?.Trim(), normalized, StringComparison.OrdinalIgnoreCase)))
            item.IsFavorite = favorite;
    }

    private void HideNewsUrl(string? link)
    {
        if (string.IsNullOrWhiteSpace(link)) return;
        var normalized = link.Trim();
        if (!_configuration.HiddenNewsUrls.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            _configuration.HiddenNewsUrls.Add(normalized);
        if (!_configuration.ReadNewsUrls.Contains(normalized, StringComparer.OrdinalIgnoreCase))
            _configuration.ReadNewsUrls.Add(normalized);
        _configurationManager.Save(_configuration);
        foreach (var item in _fetchedNews)
        {
            if (string.Equals(item.Link?.Trim(), normalized, StringComparison.OrdinalIgnoreCase))
            {
                item.IsRead = true;
                item.IsHidden = true;
            }
        }
    }

    private void AutoHideExpiredNews()
    {
        if (_configuration.AutoHideNewsAfterMinutes <= 0) return;
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-_configuration.AutoHideNewsAfterMinutes);
        for (var i = _fetchedNews.Count - 1; i >= 0; i--)
        {
            var item = _fetchedNews[i];
            if (!item.IsHidden && !item.IsRead && item.Published.HasValue && item.Published.Value.ToUniversalTime() <= cutoff)
            {
                item.IsRead = true;
                item.IsHidden = true;
                if (!string.IsNullOrWhiteSpace(item.Link))
                    HideNewsUrl(item.Link);
            }
        }
    }

    private void PermanentlyHideExpiredNews()
    {
        var days = Math.Clamp(_configuration.PermanentlyHideNewsAfterDays, 1, 3650);
        var cutoff = DateTimeOffset.UtcNow.AddDays(-days);
        var expiredItems = _fetchedNews
            .Where(item => item.Published.HasValue && item.Published.Value.ToUniversalTime() <= cutoff)
            .ToList();
        foreach (var item in expiredItems)
        {
            item.IsRead = true;
            item.IsHidden = true;
            if (!string.IsNullOrWhiteSpace(item.Link))
                HideNewsUrl(item.Link);
            _fetchedNews.Remove(item);
        }
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _timer.Dispose();
            _trayIcon.Visible = false;
            _trayIcon.Dispose();
            _applicationIcon?.Dispose();
        }
        base.Dispose(disposing);
    }

    protected override void SetVisibleCore(bool value) => base.SetVisibleCore(false);
}
