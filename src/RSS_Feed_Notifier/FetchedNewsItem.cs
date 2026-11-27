namespace RSSFeedNotifier;

public sealed class FetchedNewsItem
{
    public required string FeedName { get; init; }
    public required string FeedKey { get; init; }
    public bool IsRead { get; set; }
    public bool IsHidden { get; set; }
    public bool IsFavorite { get; set; }
    public string Status => IsFavorite ? "✓" : IsRead ? string.Empty : "●";
    public required string Title { get; init; }
    public required string Summary { get; init; }
    public string? Link { get; init; }
    public DateTimeOffset? Published { get; init; }
    public string? ImageUrl { get; init; }
}
