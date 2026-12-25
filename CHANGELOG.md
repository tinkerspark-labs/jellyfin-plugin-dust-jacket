# Changelog

## 0.2.5.0 (2026-12-25)

The fallback store now covers the title-and-author search too.

- For a book with no ASIN, when your store's search finds no edition at all, the plugin searches the fallback store once. A book sold only in another country's store used to stay unmatched.
- A search that finds editions, or fails, makes no second request.

## 0.2.4.0 (2026-12-20)

A second store to ask, for books the first store does not sell.

- New setting "Fallback store" (default: United States). When Audnexus or Audible has no record of a book in your store, the plugin asks this second store once. A book sold only in another country's store used to come back empty.
- Choose "No other store" to turn it off. A service that is down, rate-limited or paused does not trigger the second request.

## 0.2.3.1 (2026-12-14)

A fix for books that came out with no series.

- Audible is now asked for a book's series, or its number in the series, when Audnexus has none. With Audible's catalogue on, a book that is in no series costs one Audible request.
- Tidying inside the plugin, with no change in behaviour.

## 0.2.3.0 (2026-12-13)

Two fixes to series tags, and tidying.

- With "Series" ticked under "Never touch these fields", the tidy-up after a library scan now leaves a book's series tags alone. It used to rewrite them when they disagreed with each other.
- A tag typed without the space, such as "Series:Name", is now treated as your own tag. It was seen as a clash that could never be cleared, so the book was rewritten after every scan.
- The plugin now tells Audnexus and Audible which version it is.
- The settings page says once, not twice, to tick Dust Jacket for each audiobook library.

## 0.2.2.0 (2026-12-09)

Better matching for books without an ASIN.

- When Audible's search finds nothing for a title, the plugin now searches once more with the bracketed phrases removed, such as "(A Full Cast Production)" or "(Dramatized Adaptation)". Audible's own titles usually leave them out, so these books were never matched. A match still needs exactly one edition with the same author, narrator and running time.

## 0.2.1.0 (2026-12-09)

A settings entry in the admin menu, and an option to use the source's title.

- Dust Jacket now has its own entry in the left-hand menu of the admin area, so the settings and statistics are one click away.
- New tick box "Use the book's title from the source", off by default. A title usually comes from the file name. When ticked, Jellyfin applies the source's title when you refresh with "Replace all metadata" (and the option above is set to Replace). A title you locked is kept.

## 0.2.0.0 (2026-12-08)

Fields you can protect, and books that cover a range of a series.

- The settings page has a tick box for each field the plugin should never touch: series, description, year, genres, authors, narrators, publisher, rating and cover. A ticked field keeps what the book has, even if it is empty.
- A box set that covers several books, such as books 1 to 3, now gets book number 1 and the tags `Series Position: 1` and `Series Position End: 3`. Before, a range gave the book no number. Ranges are read from Audnexus, Audible and metadata.json files.
- The settings page and the README say that Dust Jacket must be ticked as a metadata downloader on each audiobook library, and that "Search for missing metadata" is the refresh to use.

## 0.1.1.0 (2026-12-07)

Fixes from a code audit, and a lookup cache that survives restarts.

- A book whose tags you locked is no longer touched by the series tag clean-up.
- After a lookup fails even after its retries, Audnexus and Audible are left alone for 5 minutes instead of being tried again for every book.
- Series collections keep books you added to them yourself, and nothing is changed when the library lists no audiobooks at all.
- The statistics page reads the people of all books in one query instead of one per book.
- Audible is no longer asked about a complete book that is in no series.
- The Audnexus cache key includes the service address, so switching to a self-hosted Audnexus does not serve old answers.
- Answers from Audnexus and Audible are saved in the server's data folder and read back after a restart, so a restart does not ask the services about every book again.
- The GitHub Actions used by the workflows are pinned to commit hashes.

## 0.1.0.0 (2026-12-03)

First release. Gives audiobooks the data Jellyfin does not have: series and book number (including half-books such as 3.5), narrators, summary, year,
genres, publisher, rating, the Audible id and cover art. It reads your own `metadata.json` files first, then Audnexus, and Audible's catalogue (on by
default, with Australia as the default region; it can be switched off). It keeps one collection per series and never overwrites what you set yourself.
The settings page shows statistics for administrators: how many audiobooks are complete, and what the plugin added or updated, by source.
Tested on a throwaway Jellyfin 12.4 server with made-up books; it has not been used on a large library yet.
