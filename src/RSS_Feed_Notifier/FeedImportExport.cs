using System.Text.Json;

namespace RSSFeedNotifier;

public static class FeedImportExport
{
    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static void Export(string path, IEnumerable<FeedConfiguration> feeds)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        var exportItems = feeds.Select(feed => new FeedExportItem(
            feed.Name, feed.Url, feed.Enabled, feed.ShowInNotifications)).ToList();
        File.WriteAllText(path, JsonSerializer.Serialize(exportItems, JsonOptions));
    }

    public static List<FeedConfiguration> Import(string path)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(path);
        using var document = JsonDocument.Parse(File.ReadAllText(path));
        var root = document.RootElement;
        if (root.ValueKind == JsonValueKind.Object)
        {
            if (!TryGetProperty(root, "feeds", out root))
                throw new JsonException("The JSON file must contain a feed array or a 'feeds' array.");
        }
        if (root.ValueKind != JsonValueKind.Array)
            throw new JsonException("The JSON file must contain an array of feed URLs or feed objects.");

        var result = new List<FeedConfiguration>();
        var seenUrls = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var element in root.EnumerateArray())
        {
            string? name = null;
            string? url;
            var enabled = true;
            var showInNotifications = true;
            if (element.ValueKind == JsonValueKind.String)
            {
                url = element.GetString();
            }
            else if (element.ValueKind == JsonValueKind.Object)
            {
                url = TryGetProperty(element, "url", out var urlElement) && urlElement.ValueKind == JsonValueKind.String
                    ? urlElement.GetString()
                    : null;
                if (TryGetProperty(element, "name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String)
                    name = nameElement.GetString();
                if (TryGetProperty(element, "enabled", out var enabledElement)
                    && (enabledElement.ValueKind == JsonValueKind.True || enabledElement.ValueKind == JsonValueKind.False))
                    enabled = enabledElement.GetBoolean();
                if (TryGetProperty(element, "showInNotifications", out var showNotificationsElement)
                    && (showNotificationsElement.ValueKind == JsonValueKind.True || showNotificationsElement.ValueKind == JsonValueKind.False))
                    showInNotifications = showNotificationsElement.GetBoolean();
            }
            else
            {
                throw new JsonException("Each feed must be a URL string or an object containing a URL.");
            }

            url = url?.Trim();
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri)
                || (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps))
                throw new JsonException($"Invalid feed URL: {url ?? "(missing)"}");
            if (!seenUrls.Add(url))
                continue;

            result.Add(new FeedConfiguration
            {
                Name = string.IsNullOrWhiteSpace(name) ? uri.Host : name.Trim(),
                Url = url,
                Enabled = enabled,
                ShowInNotifications = showInNotifications
            });
        }
        return result;
    }

    private static bool TryGetProperty(JsonElement element, string name, out JsonElement value)
    {
        foreach (var property in element.EnumerateObject())
        {
            if (string.Equals(property.Name, name, StringComparison.OrdinalIgnoreCase))
            {
                value = property.Value;
                return true;
            }
        }
        value = default;
        return false;
    }

    private sealed record FeedExportItem(string Name, string Url, bool Enabled, bool ShowInNotifications);
}
