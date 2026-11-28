# RSS Feed Notifier

A Windows system-tray application that periodically reads RSS 2.0 and Atom feeds and displays new items with persistent Windows toast notifications.

## Build

Requirements: Windows, .NET 8 SDK, and Visual Studio with the .NET desktop development workload.

```powershell
dotnet restore RSS_Feed_Notifier.slnx
dotnet build RSS_Feed_Notifier.slnx -c Release
dotnet test RSS_Feed_Notifier.slnx -c Release
```

Run `src/RSS_Feed_Notifier/bin/Release/net8.0-windows10.0.17763.0/RSSFeedNotifier.exe`.

## Startup behavior

When the application starts, it immediately fetches every enabled RSS feed before applying the periodic polling interval.

## Usage

- Double-click the tray icon or select **News** to refresh feeds and view fetched RSS news, filter by a specific feed, mark items read, optionally show hidden items, and open an item's link in the default browser.
- The Settings window is sized to show all settings and custom color controls. Use **Settings** to choose Custom, Light, Dark, or System appearance, set custom window/grid/text colors, and import/export feeds as JSON.
- Use **Settings** to automatically mark as read and hide news older than the configured number of days from publication; use 0 to disable it. A separate permanent-hide age (30 days by default) removes older items from News and keeps their article URLs hidden. Notification timeout is configured in seconds.
- News toolbar controls use shared vertical middle-line alignment; use **Refresh** in the News window to fetch and reload the news grid.
- Double-click or open a news row to mark it read and hide it; hovering over a row for the configured Preview tooltip delay shows its 300 px-wide summary area and top-aligned image preview with a thin black border when an article image is available. The delay defaults to 1,000 ms and is configurable in Settings.
- Unread news rows use bold text and a red-dot status column; read rows use regular text. Right-click a News grid column header to choose visible columns; Title is always shown, and other selections persist.
- Notifications include a feed item image, scaled to a maximum longest side of 80 pixels when an image URL is available.
- Read and hidden article URLs are permanently stored and matched across RSS feeds, so a shared article keeps its read status.
- Tables use the full working-screen width by default and retain saved column widths afterward.
- Select **Feeds** to add or edit feeds using the feed editor. Choose **Show In Notifications** per feed to control new-item alerts (enabled by default); the Feeds grid shows this setting in a single native checkbox column. Enter or leave the URL field to fetch the feed name automatically.
- Window sizes, positions, and grid column widths are remembered across sessions.
- Select **Settings** to configure polling, notification duration, and startup behavior. The entire initial startup fetch is silent (including errors), and first-time feed fetches silently establish the feed baseline; later new items use persistent Windows notifications. Multiple new items are summarized with their count, and selecting that notification opens News.
- Select **Check now** to fetch feeds immediately.
- Select **Exit** to close the application.

Configuration is saved at `%LOCALAPPDATA%\RSSFeedNotifier\config.json`.
