namespace RSSFeedNotifier;

public sealed class FeedsForm : Form
{
    private readonly ConfigurationManager _configurationManager;
    private readonly AppConfiguration _configuration;
    private readonly BindingSource _source = new();
    private readonly DataGridView _grid = new();

    public FeedsForm(ConfigurationManager configurationManager, AppConfiguration configuration)
    {
        _configurationManager = configurationManager;
        _configuration = configuration;
        Text = "Feeds";
        Size = new Size(700, 420);
        MinimumSize = new Size(600, 350);
        StartPosition = FormStartPosition.CenterScreen;
        ApplicationIconProvider.Apply(this);

        var clone = _configuration.Feeds.Select(f => new FeedConfiguration
        {
            Name = f.Name, Url = f.Url, Enabled = f.Enabled, ShowInNotifications = f.ShowInNotifications,
            LastSeenId = f.LastSeenId, LastNewItemsUpdateUtc = f.LastNewItemsUpdateUtc
        }).ToList();
        _source.DataSource = clone;
        _grid.DataSource = _source;
        _grid.Dock = DockStyle.Fill;
        _grid.AllowUserToAddRows = false;
        _grid.ReadOnly = false;
        _grid.EditMode = DataGridViewEditMode.EditOnEnter;
        _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
        _grid.MultiSelect = false;
        _grid.AutoGenerateColumns = true;
        _grid.AutoSizeColumnsMode = DataGridViewAutoSizeColumnsMode.Fill;
        _grid.CellFormatting += (_, e) =>
        {
            if (_grid.Columns[e.ColumnIndex].DataPropertyName == nameof(FeedConfiguration.LastNewItemsUpdateUtc))
            {
                e.Value = e.Value is DateTimeOffset timestamp ? timestamp.ToLocalTime().ToString("g") : "Never";
                e.FormattingApplied = true;
            }
        };

        var panel = new Panel { Dock = DockStyle.Bottom, Height = 50 };
        var add = new Button { Text = "Add", Width = 100, Left = 10, Top = 10 };
        add.Click += (_, _) =>
        {
            using var editor = new FeedEditorForm(null, _configurationManager, _configuration);
            if (editor.ShowDialog(this) == DialogResult.OK)
                _source.Add(editor.Feed);
        };
        var edit = new Button { Text = "Edit", Width = 100, Left = 115, Top = 10 };
        edit.Click += (_, _) =>
        {
            if (_grid.CurrentRow?.DataBoundItem is FeedConfiguration current)
                EditFeed(current);
        };
        _grid.CellDoubleClick += (_, e) =>
        {
            if (e.RowIndex >= 0 && _grid.Rows[e.RowIndex].DataBoundItem is FeedConfiguration feed)
                EditFeed(feed);
        };
        var remove = new Button { Text = "Remove", Width = 100, Left = 220, Top = 10 };
        remove.Click += (_, _) =>
        {
            if (_grid.CurrentRow?.DataBoundItem is not FeedConfiguration feed) return;
            var confirmation = MessageBox.Show(this,
                $"Are you sure you want to remove the feed '{feed.Name}'?",
                "Confirm feed removal", MessageBoxButtons.YesNo, MessageBoxIcon.Warning,
                MessageBoxDefaultButton.Button2);
            if (confirmation == DialogResult.Yes)
                _source.Remove(feed);
        };
        var cancel = new Button { Text = "Cancel", Width = 100, Left = panel.Width - 210, Top = 10, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        var save = new Button { Text = "Save", Width = 100, Left = panel.Width - 105, Top = 10, Anchor = AnchorStyles.Top | AnchorStyles.Right };
        save.Click += SaveFeeds;
        panel.Controls.AddRange(new Control[] { add, edit, remove, cancel, save });

        Controls.Add(_grid);
        Controls.Add(panel);

        new WindowLayoutManager(_configurationManager, _configuration)
            .Attach(this, "Feeds", ("FeedsGrid", _grid));

        new ThemeManager(_configuration).Apply(this);

        if (_grid.Columns.Contains(nameof(FeedConfiguration.LastSeenId)))
            _grid.Columns[nameof(FeedConfiguration.LastSeenId)].Visible = false;
        if (_grid.Columns.Contains(nameof(FeedConfiguration.ShowInNotifications)))
        {
            var notifyColumn = _grid.Columns[nameof(FeedConfiguration.ShowInNotifications)];
            notifyColumn.HeaderText = "Show In Notifications";
            notifyColumn.FillWeight = 18;
            notifyColumn.DisplayIndex = 0;
        }
        if (_grid.Columns.Contains(nameof(FeedConfiguration.LastNewItemsUpdateUtc)))
        {
            var updatedColumn = _grid.Columns[nameof(FeedConfiguration.LastNewItemsUpdateUtc)];
            updatedColumn.HeaderText = "Latest new items update";
            updatedColumn.DefaultCellStyle.Format = "g";
            updatedColumn.DefaultCellStyle.NullValue = "Never";
            updatedColumn.FillWeight = 25;
            updatedColumn.DisplayIndex = _grid.Columns.Count - 1;
        }
        if (_grid.Columns.Contains(nameof(FeedConfiguration.Name)))
            _grid.Columns[nameof(FeedConfiguration.Name)].FillWeight = 25;
        if (_grid.Columns.Contains(nameof(FeedConfiguration.Url)))
            _grid.Columns[nameof(FeedConfiguration.Url)].FillWeight = 50;

        ConfigureFeedGridEditing(_grid);
    }

    public static void ConfigureFeedGridEditing(DataGridView grid)
    {
        grid.ReadOnly = false;
        grid.EditMode = DataGridViewEditMode.EditOnEnter;
        foreach (var column in grid.Columns.Cast<DataGridViewColumn>().ToList())
        {
            var editable = column.DataPropertyName == nameof(FeedConfiguration.Enabled)
                || column.DataPropertyName == nameof(FeedConfiguration.ShowInNotifications);
            column.ReadOnly = !editable;
            if (editable && column is not DataGridViewCheckBoxColumn)
            {
                var index = column.Index;
                grid.Columns.Remove(column);
                var checkColumn = new DataGridViewCheckBoxColumn
                {
                    Name = column.Name,
                    HeaderText = column.HeaderText,
                    DataPropertyName = column.DataPropertyName,
                    FillWeight = column.FillWeight,
                    DisplayIndex = column.DisplayIndex,
                    ReadOnly = false
                };
                grid.Columns.Insert(index, checkColumn);
            }
            else if (editable)
            {
                column.ReadOnly = false;
            }
        }
    }

    private void EditFeed(FeedConfiguration current)
    {
        using var editor = new FeedEditorForm(current, _configurationManager, _configuration);
        if (editor.ShowDialog(this) != DialogResult.OK) return;

        var replacement = editor.Feed;
        current.Name = replacement.Name;
        current.Url = replacement.Url;
        current.Enabled = replacement.Enabled;
        current.ShowInNotifications = replacement.ShowInNotifications;
        current.LastNewItemsUpdateUtc = replacement.LastNewItemsUpdateUtc;
        _grid.Refresh();
    }

    private void SaveFeeds(object? sender, EventArgs e)
    {
        var feeds = _source.Cast<FeedConfiguration>().ToList()
            .Where(f => !string.IsNullOrWhiteSpace(f.Url))
            .Select(f =>
            {
                if (!Uri.TryCreate(f.Url, UriKind.Absolute, out var uri) ||
                    (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                    throw new ArgumentException($"Invalid URL: {f.Url}");
                f.Name = string.IsNullOrWhiteSpace(f.Name) ? uri.Host : f.Name.Trim();
                f.Url = f.Url.Trim();
                return f;
            }).ToList();

        try
        {
            _configuration.Feeds = feeds;
            _configurationManager.Save(_configuration);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Invalid feed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
