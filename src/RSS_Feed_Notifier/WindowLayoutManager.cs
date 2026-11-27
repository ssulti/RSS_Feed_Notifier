namespace RSSFeedNotifier;

public sealed class WindowLayoutManager
{
    private readonly ConfigurationManager _configurationManager;
    private readonly AppConfiguration _configuration;

    public WindowLayoutManager(ConfigurationManager configurationManager, AppConfiguration configuration)
    {
        _configurationManager = configurationManager;
        _configuration = configuration;
        _configuration.WindowLayouts ??= new Dictionary<string, WindowLayout>();
    }

    public void Attach(Form form, string windowName, params (string GridName, DataGridView Grid)[] grids)
    {
        var hasSavedLayout = _configuration.WindowLayouts.TryGetValue(windowName, out var layout);
        layout ??= new WindowLayout();

        if (windowName is "AddFeedEditor" or "EditFeedEditor" && hasSavedLayout)
            layout.Height = FeedEditorForm.GetReducedEditorHeight(layout.Height);

        if (!hasSavedLayout && grids.Length > 0)
        {
            var workingArea = Screen.PrimaryScreen?.WorkingArea ?? new Rectangle(0, 0, 1200, 800);
            form.StartPosition = FormStartPosition.CenterScreen;
            form.Width = workingArea.Width;
            form.Height = (int)(workingArea.Height * 0.8);
            layout.Width = form.Width;
            layout.Height = form.Height;
        }

        if (layout.Width > 0 && layout.Height > 0)
        {
            form.Size = new Size(layout.Width, layout.Height);
            if (layout.X >= 0 && layout.Y >= 0)
            {
                form.StartPosition = FormStartPosition.Manual;
                form.Location = new Point(layout.X, layout.Y);
            }
            if (layout.Maximized)
                form.WindowState = FormWindowState.Maximized;
        }

        foreach (var (gridName, grid) in grids)
        {
            foreach (DataGridViewColumn column in grid.Columns)
            {
                var key = $"{gridName}.{column.Index}";
                if (layout.GridColumnWidths.TryGetValue(key, out var width) && width >= column.MinimumWidth)
                    column.Width = width;
            }
        }

        var saveTimer = new System.Windows.Forms.Timer { Interval = 150 };
        saveTimer.Tick += (_, _) =>
        {
            saveTimer.Stop();
            Save(form, windowName, grids);
        };

        void RequestSave()
        {
            if (form.IsDisposed || form.WindowState == FormWindowState.Minimized)
                return;
            saveTimer.Stop();
            saveTimer.Start();
        }

        form.SizeChanged += (_, _) => RequestSave();
        form.Move += (_, _) => RequestSave();
        form.FormClosed += (_, _) =>
        {
            saveTimer.Stop();
            Save(form, windowName, grids);
            saveTimer.Dispose();
        };

        foreach (var (_, grid) in grids)
            grid.ColumnWidthChanged += (_, _) => RequestSave();
    }

    public static bool TryGetSavedSize(AppConfiguration configuration, string windowName, out Size size)
    {
        size = Size.Empty;
        if (configuration.WindowLayouts.TryGetValue(windowName, out var layout)
            && layout.Width > 0 && layout.Height > 0)
        {
            size = new Size(layout.Width, layout.Height);
            return true;
        }
        return false;
    }

    private void Save(Form form, string windowName, (string GridName, DataGridView Grid)[] grids)
    {
        if (form.WindowState == FormWindowState.Minimized) return;
        var layout = _configuration.WindowLayouts.GetValueOrDefault(windowName) ?? new WindowLayout();
        layout.Maximized = form.WindowState == FormWindowState.Maximized;

        if (form.WindowState == FormWindowState.Normal)
        {
            layout.X = form.Location.X;
            layout.Y = form.Location.Y;
            layout.Width = form.Width;
            layout.Height = form.Height;
        }

        foreach (var (gridName, grid) in grids)
        {
            foreach (DataGridViewColumn column in grid.Columns)
                layout.GridColumnWidths[$"{gridName}.{column.Index}"] = column.Width;
        }

        _configuration.WindowLayouts[windowName] = layout;
        _configurationManager.Save(_configuration);
    }
}
