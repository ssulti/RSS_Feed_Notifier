using System.Net.Http;
using System.Text.RegularExpressions;
using System.Xml.Linq;

namespace RSSFeedNotifier;

public sealed class RSSFeedParser
{
    private readonly HttpClient _http;

    public RSSFeedParser(HttpClient? httpClient = null)
    {
        _http = httpClient ?? new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        _http.DefaultRequestHeaders.UserAgent.ParseAdd("RSSFeedNotifier/1.0");
    }

    public async Task<string?> FetchFeedNameAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("A valid HTTP or HTTPS feed URL is required.", nameof(url));

        await using var stream = await _http.GetStreamAsync(uri, cancellationToken);
        var document = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken);
        var root = document.Root ?? throw new InvalidDataException("The feed is not valid XML.");
        XElement? titleElement;

        if (root.Name.LocalName == "feed")
            titleElement = root.Elements().FirstOrDefault(e => e.Name.LocalName == "title");
        else
            titleElement = root.Descendants().FirstOrDefault(e => e.Name.LocalName == "channel")?
                .Elements().FirstOrDefault(e => e.Name.LocalName == "title");

        var title = titleElement?.Value;
        return string.IsNullOrWhiteSpace(title) ? null : CleanText(title);
    }

    public async Task<IReadOnlyList<FeedItem>> ParseAsync(string url, CancellationToken cancellationToken = default)
    {
        if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
            throw new ArgumentException("A valid HTTP or HTTPS feed URL is required.", nameof(url));

        await using var stream = await _http.GetStreamAsync(uri, cancellationToken);
        var document = await XDocument.LoadAsync(stream, LoadOptions.None, cancellationToken);
        var root = document.Root ?? throw new InvalidDataException("The feed is not valid XML.");

        var itemElements = root.Name.LocalName == "feed"
            ? root.Elements().Where(e => e.Name.LocalName == "entry")
            : root.Descendants().Where(e => e.Name.LocalName == "item");

        var items = new List<FeedItem>();
        foreach (var element in itemElements)
        {
            var title = ChildText(element, "title") ?? "Untitled";
            var summary = ChildText(element, "description") ?? ChildText(element, "summary") ?? string.Empty;
            var id = ChildText(element, "guid") ?? ChildText(element, "id") ?? ChildText(element, "link") ?? title;
            var textLink = ChildText(element, "link");
            var link = !string.IsNullOrWhiteSpace(textLink)
                ? textLink
                : element.Elements().FirstOrDefault(e => e.Name.LocalName == "link" && e.Attribute("href") is not null)?.Attribute("href")?.Value;
            var dateText = ChildText(element, "pubDate") ?? ChildText(element, "published") ?? ChildText(element, "updated");
            DateTimeOffset.TryParse(dateText, out var published);
            var imageUrl = ExtractImageUrl(element, link);

            items.Add(new FeedItem
            {
                Id = id.Trim(),
                Title = CleanText(title),
                Summary = CleanText(summary),
                Link = link?.Trim(),
                Published = dateText is null ? null : published,
                ImageUrl = imageUrl
            });
        }
        return items;
    }

    private static string? ChildText(XElement element, string localName)
    {
        return element.Elements().FirstOrDefault(e => e.Name.LocalName == localName)?.Value;
    }

    private static string? ExtractImageUrl(XElement element, string? articleLink)
    {
        foreach (var localName in new[] { "thumbnail", "content" })
        {
            foreach (var candidate in element.Descendants().Where(e => e.Name.LocalName == localName))
            {
                var url = candidate.Attribute("url")?.Value;
                if (IsHttpUrl(url)) return url;
            }
        }

        foreach (var enclosure in element.Elements().Where(e => e.Name.LocalName == "enclosure"))
        {
            var type = enclosure.Attribute("type")?.Value;
            var url = enclosure.Attribute("url")?.Value;
            if ((type?.StartsWith("image/", StringComparison.OrdinalIgnoreCase) == true || url?.Contains(".", StringComparison.Ordinal) == true)
                && IsHttpUrl(url)) return url;
        }

        var html = string.Join(" ", element.Elements()
            .Where(e => e.Name.LocalName is "description" or "summary" or "encoded")
            .Select(e => e.Value));
        var match = Regex.Match(html, "<img[^>]+src=[\\\"'](?<url>[^\\\"']+)", RegexOptions.IgnoreCase);
        if (match.Success && IsHttpUrl(match.Groups["url"].Value)) return match.Groups["url"].Value;
        return null;
    }

    private static bool IsHttpUrl(string? value)
    {
        return Uri.TryCreate(value, UriKind.Absolute, out var uri)
            && (uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps);
    }

    private static string CleanText(string value)
    {
        var withoutTags = Regex.Replace(value, "<[^>]*>", " ");
        return Regex.Replace(System.Net.WebUtility.HtmlDecode(withoutTags), "\\s+", " ").Trim();
    }
}
