# Dust Jacket

<img src="assets/dust-jacket.png" alt="Five numbered books on a shelf, including book two and a half, wearing headphones" width="480">

*Series, narrators and covers for your audiobooks.*

A plugin for [Jellyfin](https://jellyfin.org) 12.4 that gives audiobooks the data Jellyfin does not have: series name and book
number (including half-books such as 3.5), narrators, summary, year, genres, publisher, rating, the Audible ASIN and cover art.

> **Early version.** It is tested on a throwaway server with made-up books and has been used on one large library. Releases are
> listed in the install list below. Try it on a copy of your library first.

## What it does

When Jellyfin refreshes an audiobook, the plugin looks the book up and fills in:

- the series name, book number and exact position, as the tags `Series: Name` and `Series Position: 3.5` (Jellyfin does not pass a
  series name on to apps for audiobooks), and **one collection per series** with two or more books. A box set that covers books 1 to 3
  gets book number 1, `Series Position: 1` and the extra tag `Series Position End: 3`, because Jellyfin has no field for a range
- narrators and authors, summary, year, genres and cover
- the publisher (as the book's studio) and the Audible rating (out of 5, doubled to Jellyfin's 10-point community rating)
- the ASIN, shown as an editable id on the book

**Your own edits are kept.** By default the plugin only fills empty fields, also when you choose "Replace all metadata". Fields you
lock in Jellyfin are never touched, and a book you lock completely is skipped. A setting lets the source's values win instead; it
takes effect when you refresh with "Replace all metadata", and then also overwrites values you typed yourself.

## Statistics

The top of the settings page (Dashboard, **Plugins**, Dust Jacket, **Settings**) shows your library at a glance, to administrators:

- how many audiobooks there are, how many are **complete** and how many are **missing something**, with the books listed;
- how many books and details Dust Jacket **added or updated**, from your files, Audnexus and Audible;
- for each detail: how many books have it, and how many do not.

A book is complete when it has a narrator, a summary, a cover and an Audible id, and, **only if it is in a series**, its book number.

Covers: Jellyfin uses a picture already stored next to the book (for example `cover.jpg`, or a picture named like the audio file) before it
downloads one. Such a book shows as having a cover, but Dust Jacket is not credited for it.

**Installing on a library you already have:** refresh the library's metadata and what the plugin changes is counted. An ordinary
refresh only fills empty fields. A value is counted only if Dust Jacket added or changed it and the book still holds it, so what
you had already, or edit afterwards, is not. Changes made before you installed a version with statistics are not known. The record
is the file `dustjacket/credits.json` in Jellyfin's data folder. Back up Jellyfin (Dashboard, **Backups**) before the first refresh
of a large library; it takes a while, because lookups are spaced out.

## Where the data comes from

| Source | When it is used | What is sent |
|---|---|---|
| **Your `metadata.json`** next to a book (the format Audiobookshelf writes) | On by default. Its values are used first | Nothing: it is a local file |
| **[Audnexus](https://github.com/laxamentumtech/audnexus)**, a community copy of Audible's public data | Always, for books with an ASIN | The ASIN and your region |
| **Audible's catalogue** (unofficial) | **On by default.** Finds books without an ASIN, and fills whatever the sources above leave empty | The ASIN, or a book's title and author |

The ASIN is taken from the book's own Audible id, from your `metadata.json`, or from text such as `[B0XXXXXXXX]` in the title, album,
file name or folder name. Ten-digit ASINs count when they are in brackets.

Lookups are cached, spaced out, and retried politely when a service asks. The addresses can be changed, so a self-hosted Audnexus
works.

### About the Audible catalogue

It is not an official public service, and Audible's License Agreement excludes collecting product listings and descriptions and using
robots or data-gathering tools. **It is on by default: untick it in the settings if you do not accept that.** Field by field your
own file wins, then Audnexus, then Audible, and Audible is only asked when something is still missing, including a series or its book number (so a standalone book costs one Audible request). When it searches for a book
without an ASIN, it writes nothing unless **exactly one** edition fits the title and author, plus the narrator and running time where
they are known.

## Requirements

- Jellyfin **12.4 or later** (12.x).
- The **Bookshelf** plugin (from Jellyfin's plugin catalogue), because Jellyfin only creates audiobook items when it is installed.
- A library of type **Books** that holds your audiobooks.

## Install

**From the plugin repository (available from the first release):**

1. In Jellyfin's Dashboard open **Plugins**, **Manage Repositories**, **New Repository**, and add
   `https://github.com/tinkerspark-labs/jellyfin-plugin-dust-jacket/releases/latest/download/manifest.json`
2. Go back to **Plugins**, install **Dust Jacket**, and restart Jellyfin.

**From source (works today):** build it with the .NET 10 SDK, then copy
`Jellyfin.Plugin.DustJacket.dll` into a folder such as `plugins/DustJacket_0.1.0.0` in your Jellyfin data folder,
and restart Jellyfin.

```
dotnet build Jellyfin.Plugin.DustJacket -c Release
```

## Turn it on (required)

Check this for **each audiobook library**, or the plugin may do nothing: Jellyfin does not tick a new downloader for a new library,
or for a library whose list was saved before the plugin was installed.

1. Dashboard, **Libraries**, open the library's menu and choose **Manage library**.
2. Tick **Dust Jacket** under both **Metadata downloaders** and **Image fetchers** for audiobooks. Jellyfin 12.4 labels
   those two lists `(TypeOptionPluralAudioBook)`. Press **OK**.
3. Refresh the library's metadata with **Search for missing metadata** (or Replace all). Jellyfin applies a downloader change to books
   already in the library only when you do, and "Scan for new and updated files" never asks the plugin.

Series collections are updated after each library scan, or from Dashboard, **Scheduled Tasks**,
"Dust Jacket: update series collections".

## Settings

| Setting | Default |
|---|---|
| Audnexus address | `https://api.audnex.us` |
| Audible region (choose the store you buy from) | **Australia** |
| If a book is not in that store, also try | **United States** |
| When a book already has a value | Keep it and only fill what is empty |
| Fields to never touch (series, description, year, genres, authors, narrators, publisher, rating, cover) | None ticked |
| Use the book's title from the source (applied on "Replace all metadata" only) | Off |
| Use `metadata.json` files next to books | On |
| Use Audible's catalogue | **On** |
| Keep one collection per series | On |

## Known limits

- Jellyfin lists a collection's books in its own order. Sorted by name or book number they are in series order. A half-book such as
  3.5 has book number 3, so it ties with book 3 when sorted by number; the exact value is in its tag.
- Every audio file in a folder shares that folder's `metadata.json`. Audiobookshelf puts the file in the book's folder only when its
  "store metadata with item" option is on and the book is a folder.
- With the Audible catalogue, books split into several files usually do not match by search, and very common titles with more than
  50 results never do. Only the Australian, US and UK catalogue addresses have been tried.
- A book sold only in another store is "not available in this region". Dust Jacket then asks the second store in the settings (the United States by default), once per book and only for books the first store does not have. The Audible search for books without an ASIN does the same when the first store finds no edition.
- Statistics count each audiobook item Jellyfin has, so a book split into several files can count several times. Moving or renaming a
  book's file makes Jellyfin treat it as new, and its credit is lost. They have not been tried on a large library.
  When a new book is first scanned, a value that its file's own tags also hold may be counted as added by Dust Jacket.

## Development

```
dotnet test Jellyfin.Plugin.DustJacket.Tests
```

Tests use made-up data and need no network.

## Security

Found a problem? Please report it privately, see [SECURITY.md](SECURITY.md).

## Built with AI assistance

This project is developed with the help of an AI coding assistant ([Claude Code](https://claude.com/claude-code)). The assistant
writes and changes code, and a human decides what the project does, reviews the results and publishes it. Expect rough edges.

## Not affiliated

This is an independent project. It is not affiliated with or endorsed by Audible, Amazon, Audnexus, Audiobookshelf or Jellyfin.

## Licence

GPL-3.0, see [LICENSE](LICENSE). Copyright (C) 2026 Dust Jacket contributors.
