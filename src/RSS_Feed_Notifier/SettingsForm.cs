namespace RSSFeedNotifier;

public sealed class SettingsForm : Form
{
    public const int ActionButtonLeft = 500;

    private readonly ConfigurationManager _configurationManager;
    private readonly AppConfiguration _configuration;
    private readonly List<FeedConfiguration> _workingFeeds;
    private readonly CheckBox _startup = new() { Text = "Start with Windows", Left = 20, Top = 20, Width = 300 };
    private readonly NumericUpDown _poll = new() { Minimum = 1, Maximum = 1440, Left = 260, Top = 50, Width = 120 };
    private readonly NumericUpDown _timeout = new() { Minimum = 1, Maximum = 30, Increment = 1, Left = 260, Top = 90, Width = 120 };
    private readonly NumericUpDown _autoHide = new() { Minimum = 0, Maximum = 365, Increment = 1, Left = 260, Top = 130, Width = 120 };
    private readonly NumericUpDown _permanentHide = new() { Minimum = 1, Maximum = 3650, Increment = 1, Left = 260, Top = 185, Width = 120 };
    private readonly NumericUpDown _previewTooltipDelay = new() { Minimum = 0, Maximum = AppConfiguration.MaximumPreviewTooltipDelayMilliseconds, Increment = 100, Left = 260, Top = 220, Width = 120 };
    private readonly Button _importFeeds = new() { Text = "Import feeds", Left = 260, Top = 255, Width = 100 };
    private readonly Button _exportFeeds = new() { Text = "Export feeds", Left = 370, Top = 255, Width = 100 };
    private readonly ComboBox _themeMode = new() { Left = 260, Top = 290, Width = 120, DropDownStyle = ComboBoxStyle.DropDownList };
    private readonly Button _windowColor = new() { Text = "Window", Left = 260, Top = 325, Width = 100 };
    private readonly Button _gridColor = new() { Text = "Grid", Left = 260, Top = 360, Width = 100 };
    private readonly Button _textColor = new() { Text = "Text", Left = 260, Top = 395, Width = 100 };

    public SettingsForm(ConfigurationManager configurationManager, AppConfiguration configuration)
    {
        _configurationManager = configurationManager;
        _configuration = configuration;
        _workingFeeds = configuration.Feeds.Select(CloneFeed).ToList();
        Text = "Settings";
        ClientSize = new Size(650, 500);
        MinimumSize = new Size(650, 500);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ApplicationIconProvider.Apply(this);

        _themeMode.Items.AddRange(new[] { "Custom", "Light", "Dark", "System" });
        _themeMode.SelectedItem = NormalizeThemeMode(configuration.ThemeMode);

        Controls.AddRange(new Control[]
        {
            _startup,
            new Label { Text = "Check feeds every (minutes):", Left = 20, Top = 53, Width = 230 }, _poll,
            new Label { Text = "Notification timeout (seconds):", Left = 20, Top = 93, Width = 230 }, _timeout,
            new Label { Text = "Auto-hide news after (days):", Left = 20, Top = 133, Width = 230 }, _autoHide,
            new Label { Text = "0 disables automatic hiding", Left = 260, Top = 160, Width = 160, ForeColor = SystemColors.GrayText },
            new Label { Text = "Permanently hide news after (days):", Left = 20, Top = 188, Width = 235 }, _permanentHide,
            new Label { Text = "Preview tooltip delay (milliseconds):", Left = 20, Top = 223, Width = 235 }, _previewTooltipDelay,
            new Label { Text = "Feed list:", Left = 20, Top = 258, Width = 230 }, _importFeeds, _exportFeeds,
            new Label { Text = "Theme:", Left = 20, Top = 293, Width = 230 }, _themeMode,
            new Label { Text = "Custom colors:", Left = 20, Top = 328, Width = 230 }, _windowColor,
            _gridColor, _textColor
        });

        _poll.Value = _configuration.PollIntervalMinutes;
        _timeout.Value = Math.Clamp((int)Math.Round(_configuration.NotificationTimeoutMilliseconds / 1000d), 1, 30);
        _startup.Checked = _configuration.StartOnWindowsStartup;
        _autoHide.Value = Math.Clamp((int)Math.Ceiling(_configuration.AutoHideNewsAfterMinutes / 1440d), 0, 365);
        _permanentHide.Value = Math.Clamp(_configuration.PermanentlyHideNewsAfterDays, 1, 3650);
        _previewTooltipDelay.Value = Math.Clamp(_configuration.PreviewTooltipDelayMilliseconds, 0, AppConfiguration.MaximumPreviewTooltipDelayMilliseconds);

        _importFeeds.Click += (_, _) => ImportFeeds();
        _exportFeeds.Click += (_, _) => ExportFeeds();
        _windowColor.Click += (_, _) => PickColor("Window", _windowColor);
        _gridColor.Click += (_, _) => PickColor("Grid", _gridColor);
        _textColor.Click += (_, _) => PickColor("Text", _textColor);
        _themeMode.SelectedIndexChanged += (_, _) =>
        {
            UpdateCustomColorVisibility();
            _configuration.ThemeMode = NormalizeThemeMode((string?)_themeMode.SelectedItem);
            new ThemeManager(_configuration).Apply(this);
        };
        UpdateCustomColorVisibility();

        var save = new Button { Text = "OK", Width = 110, Left = ActionButtonLeft, Top = 20 };
        save.Click += SaveSettings;
        var cancel = new Button { Text = "Cancel", Width = 110, Left = ActionButtonLeft, Top = 62 };
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        Controls.AddRange(new Control[] { save, cancel });
        AcceptButton = save;
        CancelButton = cancel;

        new WindowLayoutManager(_configurationManager, _configuration).Attach(this, "Settings");
        new ThemeManager(_configuration).Apply(this);
    }

    private static FeedConfiguration CloneFeed(FeedConfiguration feed) => new()
    {
        Name = feed.Name,
        Url = feed.Url,
        Enabled = feed.Enabled,
        ShowInNotifications = feed.ShowInNotifications,
        LastSeenId = feed.LastSeenId,
        LastNewItemsUpdateUtc = feed.LastNewItemsUpdateUtc
    };

    private void ImportFeeds()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Import RSS feeds",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            var imported = FeedImportExport.Import(dialog.FileName);
            var urls = new HashSet<string>(_workingFeeds.Select(feed => feed.Url), StringComparer.OrdinalIgnoreCase);
            var added = 0;
            foreach (var feed in imported)
            {
                if (urls.Add(feed.Url))
                {
                    _workingFeeds.Add(feed);
                    added++;
                }
            }
            MessageBox.Show(this,
                $"Imported {added} new feed(s). Select OK to save the feed list and settings.",
                "Feeds imported", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not import feeds", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private void ExportFeeds()
    {
        using var dialog = new SaveFileDialog
        {
            Title = "Export RSS feeds",
            Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
            DefaultExt = "json",
            AddExtension = true,
            FileName = "feeds.json",
            OverwritePrompt = true
        };
        if (dialog.ShowDialog(this) != DialogResult.OK) return;

        try
        {
            FeedImportExport.Export(dialog.FileName, _workingFeeds);
            MessageBox.Show(this, $"Exported {_workingFeeds.Count} feed(s).", "Feeds exported",
                MessageBoxButtons.OK, MessageBoxIcon.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, ex.Message, "Could not export feeds", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static string NormalizeThemeMode(string? mode)
    {
        return mode?.Trim().ToLowerInvariant() switch
        {
            "light" => "Light",
            "dark" => "Dark",
            "custom" => "Custom",
            _ => "System"
        };
    }

    private void UpdateCustomColorVisibility()
    {
        var custom = AreCustomColorsEnabled((string?)_themeMode.SelectedItem);
        _windowColor.Enabled = custom;
        _gridColor.Enabled = custom;
        _textColor.Enabled = custom;
        _windowColor.Visible = true;
        _gridColor.Visible = true;
        _textColor.Visible = true;
    }

    public static bool AreCustomColorsEnabled(string? themeMode)
    {
        return string.Equals(themeMode?.Trim(), "Custom", StringComparison.OrdinalIgnoreCase);
    }

    private void PickColor(string target, Button button)
    {
        using var dialog = new ColorDialog { FullOpen = true, AllowFullOpen = true };
        var setting = target == "Window" ? _configuration.CustomWindowColor
            : target == "Grid" ? _configuration.CustomGridColor
            : _configuration.CustomTextColor;
        dialog.Color = ThemeManager.ParseColor(setting, SystemColors.Control);
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            var value = $"#{dialog.Color.R:X2}{dialog.Color.G:X2}{dialog.Color.B:X2}";
            if (target == "Window") _configuration.CustomWindowColor = value;
            else if (target == "Grid") _configuration.CustomGridColor = value;
            else _configuration.CustomTextColor = value;
            button.BackColor = dialog.Color;
            button.ForeColor = dialog.Color.GetBrightness() < 0.5 ? Color.White : Color.Black;
            if ((string?)_themeMode.SelectedItem == "Custom")
                new ThemeManager(_configuration).Apply(this);
        }
    }

    private void SaveSettings(object? sender, EventArgs e)
    {
        _configuration.PollIntervalMinutes = (int)_poll.Value;
        _configuration.NotificationTimeoutMilliseconds = (int)_timeout.Value * 1000;
        _configuration.StartOnWindowsStartup = _startup.Checked;
        _configuration.AutoHideNewsAfterMinutes = (int)_autoHide.Value * 1440;
        _configuration.PermanentlyHideNewsAfterDays = (int)_permanentHide.Value;
        _configuration.PreviewTooltipDelayMilliseconds = (int)_previewTooltipDelay.Value;
        _configuration.Feeds = _workingFeeds.Select(CloneFeed).ToList();
        _configuration.ThemeMode = NormalizeThemeMode((string?)_themeMode.SelectedItem);
        _configurationManager.Save(_configuration);
        DialogResult = DialogResult.OK;
    }
}
