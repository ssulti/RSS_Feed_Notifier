namespace RSSFeedNotifier;

public sealed class FeedConfiguration
{
    public string Name { get; set; } = string.Empty;
    public string Url { get; set; } = string.Empty;
    public bool Enabled { get; set; } = true;
    public bool ShowInNotifications { get; set; } = true;
    public string? LastSeenId { get; set; }
    public DateTimeOffset? LastNewItemsUpdateUtc { get; set; }
}

public sealed class AppConfiguration
{
    public const int DefaultPreviewTooltipDelayMilliseconds = 1_000;
    public const int MaximumPreviewTooltipDelayMilliseconds = 60_000;

    public int PollIntervalMinutes { get; set; } = 15;
    public int NotificationTimeoutMilliseconds { get; set; } = 5000;
    public bool StartOnWindowsStartup { get; set; }
    public int AutoHideNewsAfterMinutes { get; set; }
    public int PermanentlyHideNewsAfterDays { get; set; } = 30;
    public int PreviewTooltipDelayMilliseconds { get; set; } = DefaultPreviewTooltipDelayMilliseconds;
    public List<FeedConfiguration> Feeds { get; set; } = new();
    public List<string> HiddenNewsUrls { get; set; } = new();
    public List<string> ReadNewsUrls { get; set; } = new();
    public List<string> FavoriteNewsUrls { get; set; } = new();
    public Dictionary<string, WindowLayout> WindowLayouts { get; set; } = new();
    public Dictionary<string, bool> NewsGridColumnVisibility { get; set; } = new();
    public string ThemeMode { get; set; } = "System";
    public string CustomWindowColor { get; set; } = "#202020";
    public string CustomGridColor { get; set; } = "#303030";
    public string CustomTextColor { get; set; } = "#F3F3F3";
}

public sealed class FeedItem
{
    public required string Id { get; init; }
    public required string Title { get; init; }
    public required string Summary { get; init; }
    public string? Link { get; init; }
    public DateTimeOffset? Published { get; init; }
    public string? ImageUrl { get; init; }
}
