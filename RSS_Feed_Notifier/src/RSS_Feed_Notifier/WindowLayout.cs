namespace RSSFeedNotifier;

public sealed class WindowLayout
{
    public int X { get; set; } = -1;
    public int Y { get; set; } = -1;
    public int Width { get; set; }
    public int Height { get; set; }
    public bool Maximized { get; set; }
    public Dictionary<string, int> GridColumnWidths { get; set; } = new();
}
