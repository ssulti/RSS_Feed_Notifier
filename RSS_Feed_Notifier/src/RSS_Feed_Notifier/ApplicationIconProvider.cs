namespace RSSFeedNotifier;

internal static class ApplicationIconProvider
{
    public static void Apply(Form form)
    {
        var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
        if (icon is null)
        {
            form.Icon = SystemIcons.Application;
            return;
        }

        form.Icon = icon;
        form.Disposed += (_, _) => icon.Dispose();
    }
}
