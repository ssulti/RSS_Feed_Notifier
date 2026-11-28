# RSS Feed Notifier

## Project overview

- RSS Feed Notifier is a Windows desktop application built with C# and .NET 8.
- The rebuilt UI uses WPF on .NET 8 for reliable Windows desktop startup and tray-icon integration.
- The project is Visual Studio and `dotnet` solution compatible.
- Startup is notification-area/tray based: the main window remains hidden until a tray menu action or tray double-click opens a section.
- The application fetches RSS 2.0 and Atom feeds, stores configuration locally, maintains a news history, and creates Windows notifications.

## Application lifecycle

- Every application start immediately fetches every enabled RSS feed, followed by periodic polling at the configured interval.
- Manual refresh and **Check now** perform the same fetch operation.
- Opening **News** refreshes feeds before the News section is displayed.
- The tray icon is created in a dedicated STA native message loop.
- Tray menu actions are: **News**, **Feeds**, **Settings**, **Check now**, and **Exit**.
- Double-clicking the tray icon opens the News section.
- Tray/toast callbacks must dispatch UI changes through the main UI thread; native/activation callbacks must not directly access UI controls.
- Serialize News-window activation requests so repeated or concurrent toast activations reactivate/open one window without creating or touching duplicate instances.
- Closing the main window hides it instead of terminating the application.
- **Exit** disposes the tray icon and closes the application.

## Native tray implementation

- Use the Win32 `NOTIFYICONDATA`, tray callback window, popup menu, and message-loop APIs.
- Retain the native window procedure delegate so it is not garbage-collected.
- Use normal popup-menu command tracking and handle `WM_COMMAND` menu IDs.
- Use the application’s custom icon for the executable, every application window, and the notification-area icon.
- Remove the tray icon in `Dispose` or when the application exits.
- Keep startup code robust and construct application controls in code when WPF startup is unnecessary or difficult.
- Add startup logging for launch diagnostics and handle XAML/runtime failures safely.

## RSS feed parsing

- Parse RSS 2.0 and Atom feeds from valid HTTP or HTTPS URLs.
- Extract item ID, title, summary, article URL, and publication date.
- Extract image URLs from RSS media thumbnails, Atom content/enclosure elements, and HTML `<img>` content.
- Clean HTML tags and decode HTML entities in titles and summaries.
- Fetch and validate a feed title separately from an entered feed URL.
- Reject invalid, missing, FTP, and non-absolute feed URLs.
- Use a bounded HTTP timeout and a RSS Feed Notifier user agent.

## Feed management

- **Feeds** provides Add, Edit, Remove, and Save actions.
- Feed records contain name, URL, enabled state, per-feed **Show In Notifications** preference (default true), last-seen item ID, and the UTC time of the latest successful feed update that returned new items.
- Feeds grid shows a single native **Show In Notifications** checkbox column at the left and the latest new-items update time as its final column; feeds with no such update show Never.
- Add/Edit uses a dedicated feed editor with name, URL, enabled, and **Show In Notifications** controls; the Add editor opens with the URL field focused.
- Double-clicking a feed grid row opens that feed in the editor.
- The feed editor enforces a minimum height large enough to keep Add/Save and Cancel buttons fully visible, including when restoring an older saved layout.
- Pressing Enter or adding a feed with an empty name attempts to fetch the feed title; one Add press completes the operation after the lookup.
- A missing feed name falls back to the URL host.
- Added and edited URLs are trimmed and validated as HTTP or HTTPS.
- Removing a selected feed requires a confirmation prompt with No as the safe default.
- Saving feed changes replaces the configured feed list and triggers a feed refresh.
- Settings must fit all controls; place Import/Export feeds above Theme, with vertically stacked OK then Cancel buttons in the top-right.

## News management

- The News section filters unread and hidden items by All feeds or one selected feed.
- Keep at most one News window instance; the tray menu and all notification activations must reactivate/reuse it instead of creating duplicates.
- News history is kept to at most 500 items in memory.
- News rows show an unread red dot or favorite green tick in the status column, plus feed name, title, and publication date. Right-clicking the grid header opens persistent column visibility options; Title must always remain visible.
- Right-clicking a News row offers Open, Mark Read, and Mark Favorite/Remove Favorite actions.
- Favorites persist by normalized article URL, remain visible even when read/hidden items are otherwise hidden, and display a green tick.
- The Link column is hidden and unnecessary in the News view.
- A news item can be opened by clicking/double-clicking its row.
- Opening or double-clicking a row launches the article URL in the default browser and marks it read and hidden.
- Windows toast notifications remain in Notification Center after their on-screen banner disappears.
- The first fetch after application startup is entirely silent while refreshing every enabled feed, updating LastSeen without issuing new-item or fetch-error notifications; the first fetch after adding a feed silently establishes its LastSeen baseline.
- Newly detected items from notification-enabled feeds are summarized into one notification; disabled feeds still update LastSeen but do not contribute items to notifications. For multiple items, the notification states the number of new news items, includes the application icon image, and clicking it opens/reuses the single News window.
- Clicking a single-item new-item notification opens the article, marks the URL read and hidden in local storage, and immediately refreshes the open News grid to show its read state.
- Unread titles use bold font; read titles use regular font.
- Unread rows display a red dot in a fixed status column.
- Summaries are not grid columns; hovering over a News row for the configured Preview tooltip delay shows a custom tooltip with the item title above in bold at two points larger than the summary, publishing time and item age below the title, wrapped summary text on the left (300 px wide), and an image on the right (maximum 100 × 100 px) aligned to the summary text's top edge; feed name appears at the bottom with 15 px spacing.
- Hide the custom tooltip when a news item is double-clicked, when items are marked read, or when the pointer leaves the News window.
- The custom News tooltip uses the 512 × 512 `Assets/RSSFeedNotifier.png` image as its placeholder when the image URL is missing, empty, or unavailable; draw a 1 px black border around successfully loaded article images but not the placeholder. Image download failures must not suppress the summary.
- **Mark read** hides the currently shown unread items for All feeds or the selected feed.
- **Show hidden news** includes read and hidden items in the grid.
- Auto-hidden items follow the configured publication-age threshold.
- Hidden and read article URLs are stored permanently in `%LOCALAPPDATA%\RSSFeedNotifier\config.json`.
- News URLs, not feed IDs or titles, identify the same article across multiple RSS feeds.
- URL matching is case-insensitive and uses the normalized article URL.
- Read and hidden status are restored after application restart.
- Opening a News item prevents it from appearing as unread again.

## Feed dropdown and grid rendering

- Feed dropdown items are rebuilt safely after fetch, mark-read, refresh, and show-hidden changes.
- Dropdown rebuilding is protected by a reentrancy guard and selection handlers are detached while rebuilding.
- The selected feed key is retained when it still exists; removed feeds fall back to All feeds.
- Selection changes never rebuild controls recursively or assume controls/configuration collections are initialized.
- Filtered data is converted into actual News row controls displaying status, feed, title, and published date; the grid must not bind raw model objects without a renderer.
- Row creation is exception-safe; the custom summary/image tooltip handles empty or unavailable images with the 512 × 512 PNG placeholder.
- If rendering fails, show an empty safe row collection and log the error.

## Notifications

- Persistent Windows toast notifications show the feed name/title for one new item or the number of new items when multiple arrive together; banner disappearance must not remove them from Notification Center.
- Clicking a single-item notification opens the article URL and marks it read and hidden; clicking a multiple-item summary opens the News screen.
- The entire initial startup fetch is silent (including feed errors), and first-time feed fetches establish baselines silently.
- If an item has an image URL, download and scale it to at most 80 pixels on its longest side before using it with the notification.
- Notification image and network failures must not prevent the text notification from being shown.

## Settings

- Poll interval is configurable from 1 to 1440 minutes.
- Notification timeout is configured in Settings in seconds (1 to 30) and persisted/applied as milliseconds.
- Windows startup enable/disable is configurable.
- First-time and startup feed fetches are silent; notifications are only for new items found after the feed's LastSeen baseline is established.
- Auto-hide news delay is configured in days (0 to 365); `0` disables auto-hiding. **Preview tooltip delay** is configured in milliseconds (0 to 60,000) and defaults to 1,000 ms. Items with a publication date older than the cutoff are marked read and hidden.
- Permanently hide/ignore age is configurable from 1 to 3650 days and defaults to 30. Items older than this publication-date cutoff are marked read, their URLs are saved hidden, and the items are removed from the News list even when hidden items are shown.
- The **Start with Windows** checkbox is the first option in Settings.
- Settings imports and exports feed name, URL, enabled, and notification state as indented JSON; imports accept arrays of URL strings or feed objects and merge new URLs without duplicating configured feeds. Missing notification state defaults to enabled. Imported changes are applied when Settings is confirmed with OK. Imported changes are applied when Settings is confirmed with OK.
- Appearance modes are **Custom**, **Light**, **Dark**, and **System**.
- Custom mode provides window, grid, and text color selectors.
- Theme selection is applied to application windows and grid/control areas and persisted in configuration.
- System mode follows the Windows application light/dark setting.

## Window, layout, and screen behavior

- Persist window position, size, maximized state, and grid column widths.
- Restore layouts for News, Feeds, Settings, and feed editors.
- The main window opens to the primary working area and is hidden on tray startup.
- If no saved layout exists, grid windows use the full working-screen width and a proportion of the working height.
- Store grid width by grid name and column index.
- Debounce resize and move persistence and save once on close.
- Fixed columns such as status and link values must not be resize-dependent; the previous Link column is no longer shown.

## Configuration storage

- Store JSON configuration at `%LOCALAPPDATA%\RSSFeedNotifier\config.json`.
- Persist feeds, polling settings, notification settings, startup behavior, auto-hide settings, theme settings, read URLs, hidden URLs, favorite URLs, News grid column visibility, window layouts, and grid widths.
- Missing or invalid configuration collections are initialized defensively.
- JSON save operations should use atomic temporary-file replacement where practical.
- Configuration load failures fall back to safe defaults.

## Testing requirements

- Use xUnit and xUnit runner packages for automated tests.
- Test configuration round trips and default values, including favorite URLs, permanent-hide age, and the default-enabled feed notification preference.
- Test feed JSON import/export round trips and URL-array imports.
- Test favorite status markers and persistence.
- Test RSS 2.0 and Atom parsing, feed-name lookup, invalid URLs, image URL extraction, and article URL validation.
- Test read/hidden URL matching across duplicate article URLs and case-insensitive URL identity.
- Test theme mode support and custom colors.
- Test window layout, saved size, and grid column layout persistence helpers where possible.
- Test feed dropdown and News row behavior as testable helpers when UI automation is not available.
- Build and test after every implementation change.

## Build, test, and launch-on-request workflow

- After every code or configuration change:
  1. Compile the solution in Release mode.
  2. Run the complete test suite.
  3. Do not launch the application automatically. Launch it only when the user explicitly requests it.
- Default build/test commands:
  - `dotnet build RSS_Feed_Notifier.slnx -c Release`
  - `dotnet test RSS_Feed_Notifier.slnx -c Release --no-build`
- When the user requests a launch, use `dotnet run --project src/RSS_Feed_Notifier/RSS_Feed_Notifier.csproj -c Release` and verify the main window remains hidden and the tray icon/menu is available.
- When launched on request, verify double-click and right-click tray behavior, News/Feeds/Settings/refresh/Exit actions, and the News dropdown and grid after fetches and filter changes.
- If a requested launch is blocked by the environment, report the platform or runtime limitation instead of assuming success.

## Maintenance and changelog

- Update `CHANGELOG.md` for every change and refer to affected tests and fixes in changelog entries.
- Commit each change to git after validation; use the corresponding changelog entry verbatim as the commit message.
- Keep README and `AGENTS.md` synchronized with implemented behavior.
- Do not leave previously removed Windows Forms UI types or obsolete duplicate implementations as active startup code.

