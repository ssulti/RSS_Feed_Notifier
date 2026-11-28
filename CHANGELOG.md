# Changelog

## 2026-11-28

- Updated project-specific bin/obj ignore paths for the flattened `src/` layout, removed 282 previously tracked test build artifacts, and verified generated build folders are ignored.

## 2026-11-28

- Rearranging project tree structure

## 2026-11-28

- Switched the News tooltip placeholder from the executable's small icon to the supplied 512 × 512 RSSFeedNotifier.png asset, retaining icon fallback and adding asset-dimension test coverage.

## 2026-11-28

- Added a 1 px black border around successfully loaded News tooltip images while leaving the placeholder image unbordered.

## 2026-11-28

- Added the Settings option “Preview tooltip delay” (0–60,000 ms, default 1,000 ms), persisted it, and applied changes to an open News window with configuration round-trip/default tests.

## 2026-11-28

- Delayed News summary tooltip display until the pointer remains over a news row for one second; preserved hover across cells within the same row and added delay test coverage.

## 2026-11-28

- Fixed a disposed ContextMenuStrip crash by reusing the News column-visibility menu and disposing it only with the News window.

## 2026-11-28

- Added a News grid header right-click menu to toggle visible columns, forced Title to remain visible, and persisted choices in configuration with round-trip and visibility-rule tests.
- Top-aligned the News tooltip image with the summary text field.

## 2026-11-28

- Set the News tooltip summary text field to 300 px and derive the tooltip width from the text and image areas, with width test coverage.

## 2026-11-28

- Added slightly contrasting even/odd row colors to the News grid for easier reading across all themes, with stripe-style test coverage.

## 2026-11-28

- Moved Settings OK and Cancel buttons 20 px left, kept custom color selectors always visible, and enabled them only for Custom theme mode with test coverage.

## 2026-11-28

- Enabled direct checkbox editing for feed Enabled and Show In Notifications columns, and verified feed export/import includes and restores both settings with test coverage.

## 2026-11-28

- Reduced the Add and Edit feed windows by 60 px to a 270 px minimum; retained only a 50 px reduction when needed to keep the Save/Add and Cancel buttons visible, and added height-resize test coverage.

## 2026-11-28

- Enabled double-click editing for feed rows and increased the feed editor's minimum height so its action buttons remain fully visible with restored layouts.

## 2026-11-28

- Increased the feed editor height by 40 px and removed the duplicate notification indicator column, keeping the native notification checkbox column.

## 2026-11-28

- Added a default-enabled per-feed notification preference to Add/Edit, suppressed new-item notifications from opted-out feeds, and displayed notification eligibility with a green tick in the Feeds grid.
- Included the notification preference in feed JSON import/export and added persistence/default tests.

## 2026-11-28

- Moved the solution, application, tests, and supporting files from RSS_Feed_Notifier/ to the repository root beside AGENTS.md.

## 2026-11-28

- Consolidated the implemented feed editing, confirmation, JSON import/export, favorite, tooltip, notification, icon, settings, and test requirements in AGENTS.md.

## 2026-11-28

- Refreshed the open News grid immediately after a single-item notification marks its article read and hidden.

## 2026-11-28

- Marshalled toast activations through the main form's UI dispatcher and serialized News-window opening to prevent cross-thread/repeated-activation errors.

## 2026-11-28

- Applied the custom RSS newspaper icon to every application window as well as the executable and tray icon.

## 2026-11-28

- Added News row context actions to open, mark read, or toggle favorite.
- Persisted favorite article URLs, kept favorites visible when read/hidden news is filtered, and marked favorites with a green tick.
- Added configuration and status-marker test coverage for favorites.

## 2026-11-28

- Added JSON feed-list import/export in Settings; imports merge valid new feed URLs without duplicating configured feeds.
- Widened Settings and moved vertically stacked OK/Cancel buttons to the top-right; placed feed import/export above Theme.
- Added tests for feed JSON round-trips and URL-array imports.

## 2026-11-28

- Reused a single News window when opened from the tray menu or multiple-news toast activation.
- Added the application icon image to multiple-new-news toast notifications.

## 2026-11-28

- Added feed name at the bottom of the custom News tooltip, plus local publication time and calculated item age below the title.
- Dismissed the custom tooltip on item double-click, bulk mark-read, and when the pointer leaves the News window.

## 2026-11-28

- Widened the custom News tooltip summary area to 200 px and added a bold, two-point-larger item title above the summary and image.

## 2026-11-28

- Replaced the News grid's default summary tooltip with a custom wrapped-text and image preview; missing or unavailable images use the application icon.

## 2026-11-28

- Added a caricature newspaper-and-magnifying-glass icon for the application executable and notification-area tray icon.

## 2026-11-28

- Added a confirmation prompt before removing a selected feed.

## 2026-11-28

- Focused the URL input automatically when the Add Feed editor opens.

## 2026-11-28

- Updated agent workflow to skip automatic application launches and commit each validated change using its changelog entry as the commit message.

## 2026-11-28

- Added a permanent-hide age setting (default 30 days) that removes older published items from News and persists their article URLs as hidden.
- Moved **Start with Windows** to the first option in Settings.
- Added configuration round-trip and default coverage for permanent-hide age.

## 2026-11-28

- Changed Settings auto-hide duration to days and notification timeout to seconds while retaining minute/millisecond configuration storage.
- News older than the configured publication-age cutoff is marked read and hidden.

## 2026-11-28

- Moved the Theme and Custom colors sections lower in Settings to separate them from the auto-hide controls above.

## 2026-11-28

- Added a persisted latest-new-items update timestamp as the final column in the Feeds table.
- Reworked Settings actions into a visible bottom panel and increased the client area so all controls and OK/Cancel buttons fit.
- Made the feed editor fetch a missing feed name and complete Add with one click rather than losing the click during URL focus changes.
- Added configuration round-trip coverage for the feed update timestamp.

## 2026-11-28

- Suppressed notifications while startup and first-time feed fetches establish a baseline.
- Aggregated each fetch's new items into one notification; multi-item notifications show the count and open the News screen when selected.
- Replaced transient balloon notifications with Windows toast notifications that remain in Notification Center after the banner disappears.

## 2026-11-27

- Increased the Settings window size and minimum size so all settings and custom color controls are visible.

## 2026-11-27

- Added Custom, Light, Dark, and System theme settings.
- Added custom window, grid, and text color selectors.
- Applied the selected theme to application windows, controls, and grid views.

## 2026-11-27

- Vertically middle-aligned the News toolbar label, feed dropdown, checkbox, and buttons.

## 2026-11-27

- Hid the News table Link column.
- Added RSS image extraction and 80-pixel notification image scaling.

## 2026-11-27

- Updated News window layout persistence to save resized window dimensions and column widths after a short debounce.
- Added balloon-notification click handling to open the article and permanently mark it read.

## 2026-11-27

- Opening the News window now refreshes enabled feeds before displaying the grid.

## 2026-11-27

- Added permanent local storage for read news URLs.
- News items are identified by article URL across all RSS feeds, so duplicate URLs retain read status.
- Restored read and hidden status for fetched news after application restart.

## 2026-11-27

- Changed startup behavior to fetch enabled RSS feeds immediately when the application starts.

## 2026-11-27

- Added an RSS feed dropdown to the News window.
- Changed the news action button to **Mark read**.
- Added persisted window position, size, maximized state, and grid column widths.
- Added Add/Edit feed editor and automatic feed-name lookup from the entered URL.
- Added persistent hidden-news URL tracking so marked-read or auto-hidden articles are not shown again.
- Added **Show hidden news** checkbox to the News window.
- Added Settings option to automatically hide news after a chosen number of minutes since publication.
- News items now track feed key and read state.
- Added **Refresh** to the News window to fetch and reload news.
- Removed summaries from the news grid and display them as row tooltips.
- Set the News Link column to a fixed 50-pixel non-resizable width.
- Opening or double-clicking a news row now marks it read and hides it.
- News row summaries are displayed through row tooltip text.
- Added bold unread-row formatting and a fixed status column with a red dot for unread items.
- Added full working-screen-width defaults for grid windows.

## 2026-11-27

- Changed tray icon double-click to open the fetched RSS news list.
- Added a News window containing feed name, title, publication date, summary, and article links.
- Added article links that open in the default web browser.
- Limited the in-memory news history to the latest 500 items.
- Added tests for valid and invalid web article links.

## 2026-11-27

- Added initial Windows system-tray RSS Feed Notifier implementation.
- Added RSS 2.0 and Atom XML feed parsing.
- Added JSON configuration persistence in LocalApplicationData.
- Added editable feed and settings windows.
- Added configurable polling and Windows startup support.
- Added tray notifications and a manual “Check now” action.
- Added automated tests for configuration persistence, RSS parsing, Atom parsing, URL validation, and default configuration.
