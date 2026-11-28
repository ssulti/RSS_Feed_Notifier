namespace RSSFeedNotifier;

public sealed class FeedEditorForm : Form
{
    public const int MinimumEditorHeight = 270;

    public static int GetReducedEditorHeight(int savedHeight)
    {
        if (savedHeight <= 0) return MinimumEditorHeight;

        var heightAfterSixty = savedHeight - 60;
        if (heightAfterSixty >= MinimumEditorHeight) return heightAfterSixty;

        var heightAfterFifty = savedHeight - 50;
        if (heightAfterFifty >= MinimumEditorHeight) return heightAfterFifty;

        return Math.Max(savedHeight, MinimumEditorHeight);
    }

    private readonly RSSFeedParser _parser = new();
    private readonly TextBox _name = new() { Left = 110, Top = 20, Width = 330 };
    private readonly TextBox _url = new() { Left = 110, Top = 60, Width = 330 };
    private readonly CheckBox _enabled = new() { Text = "Enabled", Left = 110, Top = 100, Width = 200, Checked = true };
    private readonly CheckBox _showInNotifications = new() { Text = "Show In Notifications", Left = 110, Top = 130, Width = 250, Checked = true };
    private readonly Button _save = new() { Text = "Save", Width = 100, Left = 235, Top = 175 };

    public FeedEditorForm(FeedConfiguration? feed = null, ConfigurationManager? configurationManager = null, AppConfiguration? configuration = null)
    {
        Text = feed is null ? "Add RSS Feed" : "Edit RSS Feed";
        _save.Text = feed is null ? "Add" : "Save";
        Size = new Size(480, MinimumEditorHeight);
        MinimumSize = new Size(480, MinimumEditorHeight);
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterParent;
        ApplicationIconProvider.Apply(this);

        if (feed is not null)
        {
            _name.Text = feed.Name;
            _url.Text = feed.Url;
            _enabled.Checked = feed.Enabled;
            _showInNotifications.Checked = feed.ShowInNotifications;
        }

        Controls.AddRange(new Control[]
        {
            new Label { Text = "Name:", Left = 20, Top = 23, Width = 80 }, _name,
            new Label { Text = "URL:", Left = 20, Top = 63, Width = 80 }, _url,
            _enabled, _showInNotifications
        });
        _url.KeyDown += async (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true;
                await FetchNameAsync();
            }
        };
        _save.Click += async (_, _) =>
        {
            _save.Enabled = false;
            try
            {
                if (string.IsNullOrWhiteSpace(_name.Text))
                    await FetchNameAsync();
                if (!TryValidate(out var error))
                {
                    MessageBox.Show(this, error, "Invalid feed", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }
                DialogResult = DialogResult.OK;
            }
            finally { _save.Enabled = true; }
        };
        var cancel = new Button { Text = "Cancel", Width = 100, Left = 340, Top = 175 };
        cancel.Click += (_, _) => DialogResult = DialogResult.Cancel;
        Controls.AddRange(new Control[] { _save, cancel });
        if (feed is null)
            Shown += (_, _) => _url.Focus();
        if (configurationManager is not null && configuration is not null)
        {
            new WindowLayoutManager(configurationManager, configuration).Attach(this, feed is null ? "AddFeedEditor" : "EditFeedEditor");
            new ThemeManager(configuration).Apply(this);
        }
    }

    public FeedConfiguration Feed => new()
    {
        Name = _name.Text.Trim(),
        Url = _url.Text.Trim(),
        Enabled = _enabled.Checked,
        ShowInNotifications = _showInNotifications.Checked
    };

    private async Task FetchNameAsync()
    {
        if (string.IsNullOrWhiteSpace(_url.Text)) return;
        if (!Uri.TryCreate(_url.Text.Trim(), UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps)) return;

        try
        {
            var name = await _parser.FetchFeedNameAsync(_url.Text.Trim());
            if (!string.IsNullOrWhiteSpace(name)) _name.Text = name;
        }
        catch { }
    }

    private bool TryValidate(out string error)
    {
        var url = _url.Text.Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
        {
            error = "Enter a valid HTTP or HTTPS feed URL.";
            return false;
        }
        if (string.IsNullOrWhiteSpace(_name.Text))
            _name.Text = uri.Host;
        error = string.Empty;
        return true;
    }
}
