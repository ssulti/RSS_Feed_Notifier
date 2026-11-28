using Microsoft.Win32;

namespace RSSFeedNotifier;

public sealed class ThemeManager
{
    private readonly AppConfiguration _configuration;

    public ThemeManager(AppConfiguration configuration) => _configuration = configuration;

    public void Apply(Form form)
    {
        var colors = ResolveColors();
        ApplyToControl(form, colors.Window, colors.Text);
        form.BackColor = colors.Window;
        form.ForeColor = colors.Text;

        foreach (var control in GetAllControls(form))
        {
            if (control is DataGridView grid)
            {
                grid.BackgroundColor = colors.Grid;
                grid.BackColor = colors.Grid;
                grid.ForeColor = colors.Text;
                grid.GridColor = Lighten(colors.Grid, 18);
                grid.DefaultCellStyle.BackColor = colors.Grid;
                grid.DefaultCellStyle.ForeColor = colors.Text;
                grid.EnableHeadersVisualStyles = false;
                grid.ColumnHeadersDefaultCellStyle.BackColor = colors.Window;
                grid.ColumnHeadersDefaultCellStyle.ForeColor = colors.Text;
                grid.RowHeadersDefaultCellStyle.BackColor = colors.Window;
                grid.RowHeadersDefaultCellStyle.ForeColor = colors.Text;
                grid.AlternatingRowsDefaultCellStyle.BackColor = Lighten(colors.Grid, 6);
                grid.AlternatingRowsDefaultCellStyle.ForeColor = colors.Text;
            }
            else if (control is TextBoxBase or ComboBox or NumericUpDown)
            {
                control.BackColor = colors.Grid;
                control.ForeColor = colors.Text;
            }
            else if (control is Button button)
            {
                button.BackColor = Lighten(colors.Window, 12);
                button.ForeColor = colors.Text;
                button.FlatStyle = FlatStyle.Flat;
            }
            else if (control is Label or CheckBox or TableLayoutPanel or Panel)
            {
                control.BackColor = colors.Window;
                control.ForeColor = colors.Text;
            }
        }
    }

    private (Color Window, Color Grid, Color Text) ResolveColors()
    {
        var mode = string.IsNullOrWhiteSpace(_configuration.ThemeMode) ? "System" : _configuration.ThemeMode;
        if (mode.Equals("Custom", StringComparison.OrdinalIgnoreCase))
        {
            return (ParseColor(_configuration.CustomWindowColor, Color.FromArgb(32, 32, 32)),
                ParseColor(_configuration.CustomGridColor, Color.FromArgb(48, 48, 48)),
                ParseColor(_configuration.CustomTextColor, Color.FromArgb(243, 243, 243)));
        }
        if (mode.Equals("Light", StringComparison.OrdinalIgnoreCase))
            return (Color.FromArgb(240, 240, 240), Color.White, Color.FromArgb(32, 32, 32));
        if (mode.Equals("Dark", StringComparison.OrdinalIgnoreCase))
            return (Color.FromArgb(32, 32, 32), Color.FromArgb(48, 48, 48), Color.FromArgb(243, 243, 243));

        return IsSystemDarkMode()
            ? (Color.FromArgb(32, 32, 32), Color.FromArgb(48, 48, 48), Color.FromArgb(243, 243, 243))
            : (Color.FromArgb(240, 240, 240), Color.White, Color.FromArgb(32, 32, 32));
    }

    public static void ApplyNewsRowStriping(DataGridView grid)
    {
        if (grid is null) return;

        var evenColor = grid.DefaultCellStyle.BackColor;
        if (evenColor.IsEmpty)
            evenColor = grid.BackColor;

        grid.DefaultCellStyle.BackColor = evenColor;
        grid.DefaultCellStyle.ForeColor = grid.ForeColor;
        grid.AlternatingRowsDefaultCellStyle.BackColor = Lighten(evenColor, 12);
        grid.AlternatingRowsDefaultCellStyle.ForeColor = grid.ForeColor;
    }

    public static bool IsSystemDarkMode()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey("Software\\Microsoft\\Windows\\CurrentVersion\\Themes\\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0;
        }
        catch { return false; }
    }

    public static Color ParseColor(string? value, Color fallback)
    {
        if (!string.IsNullOrWhiteSpace(value))
        {
            try { return ColorTranslator.FromHtml(value); }
            catch { }
        }
        return fallback;
    }

    private static void ApplyToControl(Control control, Color window, Color text)
    {
        if (control is not DataGridView)
        {
            control.BackColor = window;
            control.ForeColor = text;
        }
    }

    private static IEnumerable<Control> GetAllControls(Control control)
    {
        foreach (Control child in control.Controls)
        {
            yield return child;
            foreach (var descendant in GetAllControls(child))
                yield return descendant;
        }
    }

    private static Color Lighten(Color color, int amount)
    {
        return Color.FromArgb(color.A,
            Math.Min(255, color.R + amount),
            Math.Min(255, color.G + amount),
            Math.Min(255, color.B + amount));
    }
}
