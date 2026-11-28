using System.Diagnostics;

namespace RSSFeedNotifier;

public sealed class NewsForm : Form
{
    public const int TooltipHoverDelayMilliseconds = AppConfiguration.DefaultPreviewTooltipDelayMilliseconds;

    private readonly IList<FetchedNewsItem> _news;
    private readonly ConfigurationManager? _configurationManager;
    private readonly AppConfiguration? _configuration;
    private readonly int _autoHideMinutes;
    private readonly Action<string?> _hideNewsUrl;
    private readonly Func<Task>? _refreshNews;
    private readonly Action<string?, bool>? _setNewsFavorite;
    private FetchedNewsItem? _contextNewsItem;
    private FetchedNewsItem? _hoveredNewsItem;
    private int _hoveredNewsRowIndex = -1;
    private readonly ComboBox _feedFilter = new()
    {
        Dock = DockStyle.None,
        Anchor = AnchorStyles.Left | AnchorStyles.Right,
        DropDownStyle = ComboBoxStyle.DropDownList,
        Height = 23,
        Margin = new Padding(4, 0, 4, 0)
    };
    private readonly CheckBox _showHidden = new()
    {
        Text = "Show hidden news",
        AutoSize = true,
        Anchor = AnchorStyles.None,
        Margin = new Padding(8, 0, 8, 0),
        TextAlign = ContentAlignment.MiddleLeft
    };
    private readonly DataGridView _grid = new();
    private readonly ContextMenuStrip _columnVisibilityMenu = new();
    private readonly NewsSummaryToolTip _summaryToolTip;
    private readonly Label _emptyLabel = new()
    {
        Text = "No RSS news is available.", Dock = DockStyle.Fill,
        TextAlign = ContentAlignment.MiddleCenter, Visible = false
    };
    private readonly System.Windows.Forms.Timer _autoHideTimer = new() { Interval = 60_000 };
    private readonly System.Windows.Forms.Timer _tooltipHoverTimer;
    private int _tooltipHoverDelayMilliseconds;

    public NewsForm(IList<FetchedNewsItem> news, int autoHideMinutes = 0, Action<string?>? hideNewsUrl = null,
        ConfigurationManager? configurationManager = null, AppConfiguration? configuration = null,
        Func<Task>? refreshNews = null, Action<string?, bool>? setNewsFavorite = null)
    {
        _news = news;
        _configurationManager = configurationManager;
        _configuration = configuration;
        _tooltipHoverDelayMilliseconds = Math.Clamp(
            configuration?.PreviewTooltipDelayMilliseconds ?? TooltipHoverDelayMilliseconds,
            0, AppConfiguration.MaximumPreviewTooltipDelayMilliseconds);
        _tooltipHoverTimer = new System.Windows.Forms.Timer
        {
            Interval = Math.Max(1, _tooltipHoverDelayMilliseconds)
        };
        _autoHideMinutes = Math.Max(0, autoHideMinutes);
        _hideNewsUrl = hideNewsUrl ?? (_ => { });
        _refreshNews = refreshNews;
        _setNewsFavorite = setNewsFavorite;
        _summaryToolTip = new NewsSummaryToolTip(_grid);
        _tooltipHoverTimer.Tick += (_, _) => ShowHoveredSummaryTooltip();
        MouseLeave += (_, _) =>
        {
            if (!Bounds.Contains(Cursor.Position))
                HideHoveredSummaryTooltip();
        };
        Text = "Fetched RSS News";
        Size = new Size(900, 520);
        MinimumSize = new Size(700, 400);
        StartPosition = FormStartPosition.CenterScreen;
        ApplicationIconProvider.Apply(this);

        var toolbar = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 40,
            ColumnCount = 5,
            Margin = Padding.Empty,
            Padding = new Padding(4, 0, 4, 0)
        };
        toolbar.RowCount = 1;
        toolbar.RowStyles.Add(new RowStyle(SizeType.Absolute, 40));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        toolbar.Controls.Add(new Label
        {
            Text = "Feed:",
            Anchor = AnchorStyles.None,
            AutoSize = true,
            TextAlign = ContentAlignment.MiddleLeft,
            Margin = new Padding(4, 0, 4, 0)
        }, 0, 0);
        toolbar.Controls.Add(_feedFilter, 1, 0);
        toolbar.Controls.Add(_showHidden, 2, 0);
        var markRead = new Button { Text = "Mark read", AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(4, 0, 4, 0) };
        markRead.Click += (_, _) => MarkRead();
        toolbar.Controls.Add(markRead, 3, 0);
        var refresh = new Button { Text = "Refresh", AutoSize = true, Anchor = AnchorStyles.None, Margin = new Padding(4, 0, 4, 0) };
        refresh.Click += async (_, _) =>
        {
            refresh.Enabled = false;
            try
            {
                if (_refreshNews is not null)
                    await _refreshNews();
                PopulateFeedFilter();
                RefreshGrid();
            }
            finally { refresh.Enabled = true; }
        };
        toolbar.Controls.Add(refresh, 4, 0);

        _grid.Dock = DockStyle.Fill;
        _grid.ReadOnly = true;
        _grid.AllowUserToAddRows = false;
        _grid.AllowUserToDeleteRows = false;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.AutoGenerateColumns = false;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        var statusColumn = new DataGridViewTextBoxColumn
        {
            HeaderText = "",
            DataPropertyName = nameof(FetchedNewsItem.Status),
            Width = 24,
            MinimumWidth = 24,
            Resizable = DataGridViewTriState.False,
            AutoSizeMode = DataGridViewAutoSizeColumnMode.None
        };
        _grid.Columns.Add(statusColumn);
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Feed", DataPropertyName = nameof(FetchedNewsItem.FeedName), FillWeight = 18 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Title", DataPropertyName = nameof(FetchedNewsItem.Title), FillWeight = 32 });
        _grid.Columns.Add(new DataGridViewTextBoxColumn { HeaderText = "Published", DataPropertyName = nameof(FetchedNewsItem.Published), FillWeight = 16 });
        ApplySavedColumnVisibility();
        _grid.ColumnHeaderMouseClick += (_, e) =>
        {
            if (e.Button == MouseButtons.Right)
                ShowColumnVisibilityMenu(Cursor.Position);
        };
        _grid.ShowCellToolTips = false;
        _grid.CellFormatting += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count)
                return;
            if (_grid.Rows[e.RowIndex].DataBoundItem is not FetchedNewsItem item)
                return;

            var regularFont = _grid.DefaultCellStyle.Font ?? _grid.Font;
            var rowFont = item.IsRead
                ? new Font(regularFont, FontStyle.Regular)
                : new Font(regularFont, FontStyle.Bold);
            _grid.Rows[e.RowIndex].DefaultCellStyle.Font = rowFont;

            if (e.ColumnIndex == statusColumn.Index)
            {
                e.Value = item.Status;
                if (e.CellStyle is not null)
                {
                    e.CellStyle.ForeColor = item.IsFavorite ? Color.ForestGreen : Color.Red;
                    e.CellStyle.Font = new Font(regularFont, FontStyle.Bold);
                    e.CellStyle.Alignment = DataGridViewContentAlignment.MiddleCenter;
                }
            }
        };
        _grid.CellMouseEnter += (_, e) =>
        {
            if (e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count
                || _grid.Rows[e.RowIndex].DataBoundItem is not FetchedNewsItem item)
                return;

            if (_hoveredNewsRowIndex == e.RowIndex && ReferenceEquals(_hoveredNewsItem, item))
                return;

            HideHoveredSummaryTooltip();
            _hoveredNewsItem = item;
            _hoveredNewsRowIndex = e.RowIndex;
            if (_tooltipHoverDelayMilliseconds == 0)
                ShowHoveredSummaryTooltip();
            else
                _tooltipHoverTimer.Start();
        };
        _grid.CellMouseLeave += (_, e) =>
        {
            var point = _grid.PointToClient(Cursor.Position);
            var hit = _grid.HitTest(point.X, point.Y);
            if (hit.RowIndex != _hoveredNewsRowIndex)
                HideHoveredSummaryTooltip();
        };
        _grid.MouseLeave += (_, _) => HideHoveredSummaryTooltip();
        _grid.CellMouseDown += (_, e) =>
        {
            if (e.Button != MouseButtons.Right || e.RowIndex < 0 || e.RowIndex >= _grid.Rows.Count) return;
            HideHoveredSummaryTooltip();
            _contextNewsItem = _grid.Rows[e.RowIndex].DataBoundItem as FetchedNewsItem;
            _grid.ClearSelection();
            _grid.Rows[e.RowIndex].Selected = true;
            if (e.ColumnIndex >= 0)
                _grid.CurrentCell = _grid.Rows[e.RowIndex].Cells[e.ColumnIndex];
        };
        var openMenuItem = new ToolStripMenuItem("Open");
        openMenuItem.Click += (_, _) =>
        {
            if (_contextNewsItem is not null)
                OpenNewsItem(_contextNewsItem);
        };
        var markReadMenuItem = new ToolStripMenuItem("Mark Read");
        markReadMenuItem.Click += (_, _) =>
        {
            if (_contextNewsItem is null) return;
            HideHoveredSummaryTooltip();
            HideItem(_contextNewsItem);
            RefreshGrid();
        };
        var favoriteMenuItem = new ToolStripMenuItem("Mark Favorite");
        favoriteMenuItem.Click += (_, _) =>
        {
            if (_contextNewsItem is null) return;
            HideHoveredSummaryTooltip();
            _contextNewsItem.IsFavorite = !_contextNewsItem.IsFavorite;
            _setNewsFavorite?.Invoke(_contextNewsItem.Link, _contextNewsItem.IsFavorite);
            RefreshGrid();
        };
        var rowMenu = new ContextMenuStrip();
        rowMenu.Items.AddRange(new ToolStripItem[] { openMenuItem, markReadMenuItem, favoriteMenuItem });
        rowMenu.Opening += (_, e) =>
        {
            var gridPoint = _grid.PointToClient(Cursor.Position);
            var hit = _grid.HitTest(gridPoint.X, gridPoint.Y);
            if (_contextNewsItem is null || hit.Type != DataGridViewHitTestType.Cell)
                e.Cancel = true;
            else
                favoriteMenuItem.Text = _contextNewsItem.IsFavorite ? "Remove Favorite" : "Mark Favorite";
        };
        _grid.ContextMenuStrip = rowMenu;
        _grid.CellDoubleClick += (_, e) => OpenSelectedRow(e.RowIndex);

        _feedFilter.SelectedIndexChanged += (_, _) => RefreshGrid();
        _showHidden.CheckedChanged += (_, _) =>
        {
            PopulateFeedFilter();
            RefreshGrid();
        };
        Controls.Add(_grid);
        Controls.Add(_emptyLabel);
        Controls.Add(toolbar);

        if (configurationManager is not null && configuration is not null)
        {
            new WindowLayoutManager(configurationManager, configuration).Attach(this, "News", ("NewsGrid", _grid));
            new ThemeManager(configuration).Apply(this);
        }
        ThemeManager.ApplyNewsRowStriping(_grid);

        statusColumn.Width = 24;
        statusColumn.MinimumWidth = 24;
        statusColumn.Resizable = DataGridViewTriState.False;

        PopulateFeedFilter();
        RefreshGrid();
        _autoHideTimer.Tick += (_, _) => RefreshGrid();
        _autoHideTimer.Enabled = _autoHideMinutes > 0;
    }

    public void SetPreviewTooltipDelay(int delayMilliseconds)
    {
        _tooltipHoverDelayMilliseconds = Math.Clamp(delayMilliseconds, 0,
            AppConfiguration.MaximumPreviewTooltipDelayMilliseconds);
        _tooltipHoverTimer.Stop();
        _tooltipHoverTimer.Interval = Math.Max(1, _tooltipHoverDelayMilliseconds);
        if (_hoveredNewsItem is null) return;

        if (_tooltipHoverDelayMilliseconds == 0)
            ShowHoveredSummaryTooltip();
        else
            _tooltipHoverTimer.Start();
    }

    private void ShowHoveredSummaryTooltip()
    {
        _tooltipHoverTimer.Stop();
        if (_hoveredNewsItem is null || _hoveredNewsRowIndex < 0)
            return;

        var point = _grid.PointToClient(Cursor.Position);
        var hit = _grid.HitTest(point.X, point.Y);
        if (hit.RowIndex != _hoveredNewsRowIndex
            || hit.RowIndex >= _grid.Rows.Count
            || !ReferenceEquals(_grid.Rows[hit.RowIndex].DataBoundItem, _hoveredNewsItem))
        {
            HideHoveredSummaryTooltip();
            return;
        }

        _summaryToolTip.Show(_hoveredNewsItem);
    }

    private void HideHoveredSummaryTooltip()
    {
        _tooltipHoverTimer.Stop();
        _hoveredNewsItem = null;
        _hoveredNewsRowIndex = -1;
        _summaryToolTip.Hide();
    }

    private void ApplySavedColumnVisibility()
    {
        if (_configuration is null) return;

        _configuration.NewsGridColumnVisibility ??= new Dictionary<string, bool>();
        foreach (DataGridViewColumn column in _grid.Columns)
        {
            var property = column.DataPropertyName;
            column.Visible = !CanHideNewsGridColumn(property)
                || !_configuration.NewsGridColumnVisibility.TryGetValue(property, out var visible)
                || visible;
        }
    }

    private void ShowColumnVisibilityMenu(Point screenPosition)
    {
        _columnVisibilityMenu.Items.Clear();
        foreach (DataGridViewColumn column in _grid.Columns)
        {
            var property = column.DataPropertyName;
            var menuItem = new ToolStripMenuItem(string.IsNullOrWhiteSpace(column.HeaderText) ? "Status" : column.HeaderText)
            {
                Checked = column.Visible,
                CheckOnClick = true,
                Enabled = CanHideNewsGridColumn(property)
            };
            menuItem.CheckedChanged += (_, _) => SaveColumnVisibility(column, menuItem.Checked);
            _columnVisibilityMenu.Items.Add(menuItem);
        }

        _columnVisibilityMenu.Show(screenPosition);
    }

    private void SaveColumnVisibility(DataGridViewColumn column, bool visible)
    {
        if (!CanHideNewsGridColumn(column.DataPropertyName))
        {
            column.Visible = true;
            return;
        }

        column.Visible = visible;
        if (_configuration is null) return;

        _configuration.NewsGridColumnVisibility ??= new Dictionary<string, bool>();
        _configuration.NewsGridColumnVisibility[column.DataPropertyName] = visible;
        try
        {
            _configurationManager?.Save(_configuration);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not save column visibility", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    public static bool CanHideNewsGridColumn(string propertyName)
    {
        return !string.Equals(propertyName, nameof(FetchedNewsItem.Title), StringComparison.Ordinal);
    }

    private void PopulateFeedFilter()
    {
        var selectedKey = (_feedFilter.SelectedItem as FeedFilter)?.Key;
        var feeds = _news
            .Where(n => n.IsFavorite || _showHidden.Checked || !n.IsHidden)
            .GroupBy(n => new { n.FeedKey, n.FeedName })
            .Select(g => g.Key)
            .OrderBy(f => f.FeedName)
            .Select(f => new FeedFilter(f.FeedName, f.FeedKey))
            .ToList();

        _feedFilter.BeginUpdate();
        _feedFilter.Items.Clear();
        _feedFilter.Items.Add(new FeedFilter("All feeds", null));
        foreach (var feed in feeds) _feedFilter.Items.Add(feed);

        var selectedIndex = selectedKey == null
            ? 0
            : _feedFilter.Items.Cast<FeedFilter>().ToList().FindIndex(f => f.Key == selectedKey);
        _feedFilter.SelectedIndex = selectedIndex >= 0 ? selectedIndex : 0;
        _feedFilter.EndUpdate();
    }

    public void RefreshGrid()
    {
        HideHoveredSummaryTooltip();
        ThemeManager.ApplyNewsRowStriping(_grid);
        AutoHideExpiredNews();
        var selected = _feedFilter.SelectedItem as FeedFilter;
        var feedKey = selected?.Key;
        var rows = _news
            .Where(n => n.IsFavorite || _showHidden.Checked || !n.IsHidden)
            .Where(n => feedKey == null || n.FeedKey == feedKey)
            .OrderByDescending(n => n.Published)
            .ThenBy(n => n.FeedName)
            .ToList();

        _grid.DataSource = rows;
        foreach (DataGridViewRow row in _grid.Rows)
        {
            if (row.DataBoundItem is FetchedNewsItem item)
            {
                var regularFont = _grid.DefaultCellStyle.Font ?? _grid.Font;
                row.DefaultCellStyle.Font = new Font(regularFont, item.IsRead ? FontStyle.Regular : FontStyle.Bold);
            }
        }
        _grid.Visible = rows.Count > 0;
        _emptyLabel.Visible = rows.Count == 0;
    }

    private void AutoHideExpiredNews()
    {
        if (_autoHideMinutes <= 0) return;
        var cutoff = DateTimeOffset.UtcNow.AddMinutes(-_autoHideMinutes);
        foreach (var item in _news)
        {
            if (!item.IsHidden && item.Published.HasValue && item.Published.Value.ToUniversalTime() <= cutoff)
                HideItem(item);
        }
    }

    private void MarkRead()
    {
        HideHoveredSummaryTooltip();
        var selected = _feedFilter.SelectedItem as FeedFilter;
        foreach (var item in _news)
        {
            if (!item.IsHidden && (selected?.Key == null || item.FeedKey == selected.Key))
                HideItem(item);
        }
        RefreshGrid();
    }

    private void HideItem(FetchedNewsItem item)
    {
        item.IsRead = true;
        item.IsHidden = true;
        _hideNewsUrl(item.Link);
    }

    private void OpenSelectedRow(int rowIndex)
    {
        if (rowIndex < 0 || rowIndex >= _grid.Rows.Count) return;
        if (_grid.Rows[rowIndex].DataBoundItem is FetchedNewsItem item)
            OpenNewsItem(item);
    }

    private void OpenNewsItem(FetchedNewsItem item)
    {
        HideHoveredSummaryTooltip();
        if (!item.IsHidden)
            HideItem(item);
        RefreshGrid();
        OpenLink(item.Link);
    }

    public const int TooltipTextWidth = 300;

    public static string GetSummaryTooltip(string? summary)
    {
        var text = string.IsNullOrWhiteSpace(summary) ? "No summary available." : summary.Trim();
        return text.Length <= 1000 ? text : text[..1000] + "…";
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _autoHideTimer.Dispose();
            _tooltipHoverTimer.Dispose();
            _columnVisibilityMenu.Dispose();
            _summaryToolTip.Dispose();
        }
        base.Dispose(disposing);
    }

    public static void OpenLink(string? link)
    {
        if (!TryGetWebUrl(link, out var url))
        {
            MessageBox.Show("This news item does not provide a valid web link.", "Cannot open link", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return;
        }
        try { Process.Start(new ProcessStartInfo { FileName = url, UseShellExecute = true }); }
        catch (Exception ex) { MessageBox.Show($"Could not open the link: {ex.Message}", "Cannot open link", MessageBoxButtons.OK, MessageBoxIcon.Warning); }
    }

    public static bool TryGetWebUrl(string? link, out string url)
    {
        url = link?.Trim() ?? string.Empty;
        return Uri.TryCreate(url, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    private sealed record FeedFilter(string Name, string? Key)
    {
        public override string ToString() => Name;
    }
}
