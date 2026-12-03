# Changelog

## 0.1.0.0 (2026-12-03)

First release. Gives audiobooks the data Jellyfin does not have: series and book number (including half-books such as 3.5), narrators, summary, year,
genres, publisher, rating, the Audible id and cover art. It reads your own `metadata.json` files first, then Audnexus, and Audible's catalogue (on by
default, with Australia as the default region; it can be switched off). It keeps one collection per series and never overwrites what you set yourself.
The settings page shows statistics for administrators: how many audiobooks are complete, and what the plugin added or updated, by source.
Tested on a throwaway Jellyfin 12.4 server with made-up books; it has not been used on a large library yet.
