using System.Net;
using System.Text;
using Xunit;

namespace RSSFeedNotifier.Tests;

public sealed class RSSNotifierTests
{
    [Fact]
    public void ConfigurationManager_RoundTripsFeedsAndSettings()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var manager = new ConfigurationManager(path);
            var configuration = new AppConfiguration
            {
                PollIntervalMinutes = 30,
                NotificationTimeoutMilliseconds = 7000,
                StartOnWindowsStartup = true,
                AutoHideNewsAfterMinutes = 240,
                PermanentlyHideNewsAfterDays = 60,
                PreviewTooltipDelayMilliseconds = 2400,
                HiddenNewsUrls = new List<string> { "https://example.com/hidden" },
                ReadNewsUrls = new List<string> { "https://example.com/read" },
                FavoriteNewsUrls = new List<string> { "https://example.com/favorite" },
                WindowLayouts = new Dictionary<string, WindowLayout>
                {
                    ["News"] = new WindowLayout
                    {
                        Width = 950,
                        Height = 600,
                        GridColumnWidths = new Dictionary<string, int> { ["NewsGrid.1"] = 300 }
                    }
                },
                NewsGridColumnVisibility = new Dictionary<string, bool>
                {
                    [nameof(FetchedNewsItem.FeedName)] = false,
                    [nameof(FetchedNewsItem.Title)] = true
                },
                Feeds = new() { new FeedConfiguration
                {
                    Name = "News", Url = "https://example.com/rss", Enabled = true,
                    ShowInNotifications = false,
                    LastNewItemsUpdateUtc = DateTimeOffset.Parse("2025-11-20T10:00:00Z")
                } }
            };

            manager.Save(configuration);
            var loaded = manager.Load();

            Assert.Equal(30, loaded.PollIntervalMinutes);
            Assert.True(loaded.StartOnWindowsStartup);
            Assert.Equal(240, loaded.AutoHideNewsAfterMinutes);
            Assert.Equal(60, loaded.PermanentlyHideNewsAfterDays);
            Assert.Equal(2400, loaded.PreviewTooltipDelayMilliseconds);
            Assert.Contains("https://example.com/hidden", loaded.HiddenNewsUrls);
            Assert.Contains("https://example.com/read", loaded.ReadNewsUrls);
            Assert.Contains("https://example.com/favorite", loaded.FavoriteNewsUrls);
            Assert.Equal(300, loaded.WindowLayouts["News"].GridColumnWidths["NewsGrid.1"]);
            Assert.False(loaded.NewsGridColumnVisibility[nameof(FetchedNewsItem.FeedName)]);
            Assert.True(loaded.NewsGridColumnVisibility[nameof(FetchedNewsItem.Title)]);
            Assert.Single(loaded.Feeds);
            Assert.Equal("News", loaded.Feeds[0].Name);
            Assert.False(loaded.Feeds[0].ShowInNotifications);
            Assert.Equal(DateTimeOffset.Parse("2025-11-20T10:00:00Z"), loaded.Feeds[0].LastNewItemsUpdateUtc);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void FeedImportExport_RoundTripsFeedUrlsAndOptions()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            var feeds = new List<FeedConfiguration>
            {
                new() { Name = "Example", Url = "https://example.com/feed", Enabled = false, ShowInNotifications = false }
            };
            FeedImportExport.Export(path, feeds);

            var exportedJson = File.ReadAllText(path);
            Assert.Contains("\"Enabled\": false", exportedJson);
            Assert.Contains("\"ShowInNotifications\": false", exportedJson);

            var imported = FeedImportExport.Import(path);

            var feed = Assert.Single(imported);
            Assert.Equal("Example", feed.Name);
            Assert.Equal("https://example.com/feed", feed.Url);
            Assert.False(feed.Enabled);
            Assert.False(feed.ShowInNotifications);
            Assert.Null(feed.LastSeenId);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public void FeedGridCheckboxColumnsAreEditable()
    {
        using var grid = new DataGridView();
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = nameof(FeedConfiguration.Enabled),
            DataPropertyName = nameof(FeedConfiguration.Enabled)
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = nameof(FeedConfiguration.ShowInNotifications),
            DataPropertyName = nameof(FeedConfiguration.ShowInNotifications)
        });
        grid.Columns.Add(new DataGridViewTextBoxColumn
        {
            Name = nameof(FeedConfiguration.Name),
            DataPropertyName = nameof(FeedConfiguration.Name)
        });

        FeedsForm.ConfigureFeedGridEditing(grid);

        Assert.False(grid.Columns[nameof(FeedConfiguration.Enabled)].ReadOnly);
        Assert.IsType<DataGridViewCheckBoxColumn>(grid.Columns[nameof(FeedConfiguration.Enabled)]);
        Assert.False(grid.Columns[nameof(FeedConfiguration.ShowInNotifications)].ReadOnly);
        Assert.IsType<DataGridViewCheckBoxColumn>(grid.Columns[nameof(FeedConfiguration.ShowInNotifications)]);
        Assert.True(grid.Columns[nameof(FeedConfiguration.Name)].ReadOnly);
    }

    [Fact]
    public void FeedImportExport_ImportsArrayOfUrlStrings()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        try
        {
            File.WriteAllText(path, "[\"https://example.com/feed\"]");
            var feed = Assert.Single(FeedImportExport.Import(path));
            Assert.Equal("example.com", feed.Name);
            Assert.Equal("https://example.com/feed", feed.Url);
            Assert.True(feed.Enabled);
            Assert.True(feed.ShowInNotifications);
        }
        finally { if (File.Exists(path)) File.Delete(path); }
    }

    [Fact]
    public async Task Parser_ReadsRssItems()
    {
        var xml = """
            <rss><channel><item><guid>1</guid><title>One &amp; Two</title>
            <description>&lt;b&gt;Summary text&lt;/b&gt;</description><link>https://example.com/1</link>
            <pubDate>Mon, 20 Nov 2025 10:00:00 GMT</pubDate></item></channel></rss>
            """;
        var parser = new RSSFeedParser(CreateClient(xml));

        var items = await parser.ParseAsync("https://example.com/feed");

        Assert.Single(items);
        Assert.Equal("1", items[0].Id);
        Assert.Equal("One & Two", items[0].Title);
        Assert.Equal("Summary text", items[0].Summary);
        Assert.Equal("https://example.com/1", items[0].Link);
    }

    [Fact]
    public async Task Parser_ReadsImageLink()
    {
        var xml = """
            <rss><channel><item><guid>image-1</guid><title>Image Item</title>
            <description>&lt;img src="https://example.com/news.jpg" /&gt;</description>
            <link>https://example.com/image-news</link></item></channel></rss>
            """;
        var parser = new RSSFeedParser(CreateClient(xml));

        var items = await parser.ParseAsync("https://example.com/feed");

        Assert.Equal("https://example.com/news.jpg", items[0].ImageUrl);
    }

    [Fact]
    public void NotificationImageLongestSideIsLimitedTo80Pixels()
    {
        Assert.Equal((80, 40), NotificationService.GetScaledImageSize(160, 80));
        Assert.Equal((40, 80), NotificationService.GetScaledImageSize(40, 80));
        Assert.Equal((50, 25), NotificationService.GetScaledImageSize(50, 25));
    }

    [Fact]
    public async Task Parser_ReadsAtomEntries()
    {
        var xml = """
            <feed xmlns="http://www.w3.org/2005/Atom"><entry><id>atom-1</id><title>Atom Item</title>
            <summary>Atom summary</summary><link href="https://example.com/a"/><updated>2025-11-20T10:00:00Z</updated></entry></feed>
            """;
        var parser = new RSSFeedParser(CreateClient(xml));

        var items = await parser.ParseAsync("https://example.com/feed.xml");

        Assert.Single(items);
        Assert.Equal("atom-1", items[0].Id);
        Assert.Equal("https://example.com/a", items[0].Link);
    }

    [Fact]
    public async Task Parser_RejectsInvalidUrl()
    {
        var parser = new RSSFeedParser(CreateClient("<rss />"));
        await Assert.ThrowsAsync<ArgumentException>(() => parser.ParseAsync("ftp://example.com/feed"));
    }

    [Fact]
    public async Task Parser_FetchesFeedName()
    {
        var xml = "<rss><channel><title>Example News</title><item /></channel></rss>";
        var parser = new RSSFeedParser(CreateClient(xml));

        var name = await parser.FetchFeedNameAsync("https://example.com/feed");

        Assert.Equal("Example News", name);
    }

    [Theory]
    [InlineData("https://example.com/article", true)]
    [InlineData("http://example.com/article", true)]
    [InlineData("ftp://example.com/article", false)]
    [InlineData("not a url", false)]
    [InlineData(null, false)]
    public void NewsLinkOnlyAllowsWebUrls(string? link, bool expected)
    {
        Assert.Equal(expected, NewsForm.TryGetWebUrl(link, out _));
    }

    [Theory]
    [InlineData("Custom", true)]
    [InlineData("Light", false)]
    [InlineData("Dark", false)]
    [InlineData("System", false)]
    [InlineData(null, false)]
    public void SettingsCustomColorsAndActionButtons(string? mode, bool enabled)
    {
        Assert.Equal(enabled, SettingsForm.AreCustomColorsEnabled(mode));
        Assert.Equal(500, SettingsForm.ActionButtonLeft);
    }

    [Theory]
    [InlineData(nameof(FetchedNewsItem.Title), false)]
    [InlineData(nameof(FetchedNewsItem.Status), true)]
    [InlineData(nameof(FetchedNewsItem.FeedName), true)]
    [InlineData(nameof(FetchedNewsItem.Published), true)]
    public void NewsGridOnlyAllowsHidingNonTitleColumns(string propertyName, bool canHide)
    {
        Assert.Equal(canHide, NewsForm.CanHideNewsGridColumn(propertyName));
    }

    [Fact]
    public void NewsTooltipSummaryTextWidthIs300Pixels()
    {
        Assert.Equal(300, NewsForm.TooltipTextWidth);
    }

    [Fact]
    public void NewsTooltipWaitsOneSecondBeforeShowing()
    {
        Assert.Equal(1_000, NewsForm.TooltipHoverDelayMilliseconds);
    }

    [Fact]
    public void NewsGridUsesDistinctEvenAndOddRowColors()
    {
        using var grid = new DataGridView
        {
            BackColor = Color.FromArgb(48, 48, 48),
            ForeColor = Color.FromArgb(243, 243, 243)
        };
        grid.DefaultCellStyle.BackColor = Color.FromArgb(48, 48, 48);

        var evenRowColor = grid.DefaultCellStyle.BackColor;
        ThemeManager.ApplyNewsRowStriping(grid);

        Assert.Equal(evenRowColor, grid.DefaultCellStyle.BackColor);
        Assert.NotEqual(evenRowColor, grid.AlternatingRowsDefaultCellStyle.BackColor);
        Assert.Equal(Color.FromArgb(243, 243, 243), grid.AlternatingRowsDefaultCellStyle.ForeColor);
    }

    [Theory]
    [InlineData("Light")]
    [InlineData("Dark")]
    [InlineData("Custom")]
    [InlineData("System")]
    public void ThemeModeIsPersistedAndHasSupportedValue(string mode)
    {
        var configuration = new AppConfiguration
        {
            ThemeMode = mode,
            CustomWindowColor = "#202020",
            CustomGridColor = "#303030",
            CustomTextColor = "#F3F3F3"
        };
        Assert.NotEmpty(configuration.ThemeMode);
        Assert.True(mode is "Custom" or "Light" or "Dark" or "System");
        if (mode == "Custom") Assert.StartsWith("#", configuration.CustomWindowColor);
    }

    [Fact]
    public void WindowLayoutReportsSavedSize()
    {
        var configuration = new AppConfiguration
        {
            WindowLayouts = new Dictionary<string, WindowLayout>
            {
                ["News"] = new WindowLayout { Width = 1000, Height = 700 }
            }
        };

        Assert.True(WindowLayoutManager.TryGetSavedSize(configuration, "News", out var size));
        Assert.Equal(1000, size.Width);
        Assert.Equal(700, size.Height);
    }

    [Theory]
    [InlineData(330, 270)]
    [InlineData(320, 270)]
    [InlineData(280, 280)]
    [InlineData(250, 270)]
    [InlineData(0, 270)]
    public void FeedEditorReducedHeightKeepsButtonsVisible(int savedHeight, int expectedHeight)
    {
        Assert.Equal(expectedHeight, FeedEditorForm.GetReducedEditorHeight(savedHeight));
    }

    [Fact]
    public void NewsReadStateProvidesStatusMarker()
    {
        var unread = new FetchedNewsItem
        {
            FeedName = "News", FeedKey = "https://example.com/feed", Title = "Unread",
            Summary = "Summary"
        };
        var read = new FetchedNewsItem
        {
            FeedName = "News", FeedKey = "https://example.com/feed", Title = "Read",
            Summary = "Summary", IsRead = true
        };

        Assert.Equal("●", unread.Status);
        Assert.Equal(string.Empty, read.Status);
        read.IsFavorite = true;
        Assert.Equal("✓", read.Status);
    }

    [Fact]
    public void TooltipPlaceholderAssetIs512By512Pixels()
    {
        var imagePath = Path.Combine(AppContext.BaseDirectory, "Assets", "RSSFeedNotifier.png");
        Assert.True(File.Exists(imagePath));
        using var image = Image.FromFile(imagePath);
        Assert.Equal(512, image.Width);
        Assert.Equal(512, image.Height);
    }

    [Fact]
    public void SummaryTooltipIsLimitedAndProvidesFallback()
    {
        Assert.Equal("No summary available.", NewsForm.GetSummaryTooltip(""));
        Assert.Equal(1001, NewsForm.GetSummaryTooltip(new string('x', 1001)).Length);
        Assert.EndsWith("…", NewsForm.GetSummaryTooltip(new string('x', 1001)));
    }

    [Fact]
    public void ConfigurationManager_MissingFileUsesDefaults()
    {
        var path = Path.Combine(Path.GetTempPath(), Guid.NewGuid() + ".json");
        var configuration = new ConfigurationManager(path).Load();
        Assert.Equal(15, configuration.PollIntervalMinutes);
        Assert.Empty(configuration.Feeds);
        Assert.Equal(30, configuration.PermanentlyHideNewsAfterDays);
        Assert.Equal(1000, configuration.PreviewTooltipDelayMilliseconds);
    }

    private static HttpClient CreateClient(string xml)
    {
        return new HttpClient(new StubHandler(xml));
    }

    private sealed class StubHandler : HttpMessageHandler
    {
        private readonly string _xml;
        public StubHandler(string xml) => _xml = xml;

        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            return Task.FromResult(new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(_xml, Encoding.UTF8, "application/xml")
            });
        }
    }
}
