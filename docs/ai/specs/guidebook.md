# In-game guidebook (asked for by the contributor, 2026-12-03)

ROADMAP stage 12 ("An in-game tutorial and knowledge base"). Its own pull request. The layout was chosen by the
contributor from a working mockup built from the real wiki (the window, the contents tree, the sections column and the
search palette).

## Content: the /tg/station wiki in its own words, downloaded on the player's machine

- The text is the /tg/station wiki's (wiki.tgstation13.org), word for word, formatted for the game: the wiki's rendered
  pages (templates expanded) cleaned of the wiki's own styles, scripts and edit links, its tables kept, its links between
  pages kept as guidebook links (redirects resolved), links to pages that are not in the guidebook shown as plain text.
  A table is tidied when drawn: columns empty in every row are dropped and a row with a single filled cell is shown
  below the table as a line of its own (the wiki's wide navigation boxes are otherwise unreadable in the window).
- **Licence: never shipped.** The wiki is CC BY-NC-SA 4.0, which `CONTRIBUTING.md` and D35 do not accept for shipped
  content. So neither the repository nor a build carries any of its text or images: the game ships only the list of
  page titles and the converter, and each player's own game downloads the pages from the wiki and converts them on
  that player's machine, when the player asks (below), as a browser would show them. The downloaded text keeps the
  wiki's licence and is shown with attribution: every page names its wiki page, its address and the licence at its
  foot, and the "/tg/station wiki" panel names the site and the licence; the project never redistributes it.
- **Which pages:** 324 of the wiki's 529 pages with text, the titles in
  `godot/scripts/Shared/Guidebook/GuidebookWikiPages.cs` (chosen from a scrape on 2026-12-03): dropped are blank pages,
  pages about the wiki or tg's servers and community, tg's coding guides, joke pages, content tg removed, what this port
  does not have, another game's pages, tg's server rules (the project's own rules can come later) and the pages that
  teach tg's 2D interface (HUD, Keyboard Shortcuts, Combat Mode, Starter guide, Frequently Asked Questions, What is
  SS13). Space Law stays. A listed page the wiki no longer has (or cannot give) is left out and named in the panel.
- **Contents groups** come from each page's wiki categories (Guides, Jobs, Game Modes, Chemistry, Races, Objects,
  Locations; anything else is More), the redirects to a page are its aliases for the search, and a page's last wiki
  edit is shown under its title.
- **Images:** the wiki's images the pages show, in their place, pixel-art kept sharp (no smoothing). The full-size
  station map images (both sides 1,000 px or more, on a page of the wiki's Maps category) are left out and never
  fetched, since the game has its own minimap; smaller maps of one department, such as the job pages' area maps, are
  kept like any other image. The wiki makes the thumbnails (at most 1,024 px on each side, so originals are never
  fetched: a picture the API names no thumbnail for is left out); the game decodes each, scales anything larger down to 1,024 px on its long side, and encodes it again
  (sprites, PNGs and GIFs as PNG, JPEG and WebP photos and screenshots as lossy WebP at quality 0.8), so no downloaded
  bytes are kept as they came. An animated GIF keeps its first frame, since Godot does not load GIF. An image that
  fails is left out with nothing in its place.
- **The port's own features:** pages generated from the game's own data, no prose written for them: the controls
  (every action and its key as the player has bound it, read from the keybindings at the moment the page opens; the
  page names the control preset the keys match, "SS14-style" (`KeyBindings.Defaults`) or "Classic tg"
  (`KeyBindings.ClassicTg`), DV720, and marks keys the player changed from it), the
  maps (read from the client's own `maps/map_jsons`, the folder the server's map vote reads: no message tells the
  client the server's list, so a server with other maps than the client's install is not reflected), and the settings (each option's name and range as the Settings window has them). Their
  titles name what they list. They are marked as the game's own, not the wiki's.

## Downloading (opt-in)

- **Never at startup.** Downloading sends the player's IP address to a third party, so the game contacts the wiki
  only when the player presses "Download the wiki" (or "Download again") in the guidebook. Until then the guidebook
  has only the game's own pages. The download is kept and used from then on; it is fetched again only when the
  player asks. The Esc menu's Guidebook button stays as it is.
- **The panel** (in the guidebook's style, under the contents): with no download, "/tg/station wiki", a line saying
  the pages are downloaded from wiki.tgstation13.org when asked and that this sends your IP address to that site, and
  "Download the wiki"; while downloading, a progress bar with "Downloading 120 of 324 pages" (then "... pictures")
  and Cancel; errors in the panel itself ("The download failed: ..."); once downloaded, how many pages, the day, the
  licence and "Download again", and the pages that could not be downloaded, if any. The pages then appear in the
  contents and the search.
- **Polite to the wiki.** The MediaWiki API only (`api.php`): `action=query` with `prop=revisions|redirects` for the
  pages' last edits and redirects (50 titles a request), `action=parse` (`prop=text|categories`) for each page, and
  `action=query&prop=imageinfo` with `iiurlwidth=1024&iiurlheight=1024` for the pictures' thumbnails (50 a
  request), then the thumbnails themselves. A generic User-Agent, `AnomalyStation-Guidebook/1.0`, with nothing about
  the player or the project's people. At most 2 requests in flight and their starts at least 250 ms apart (at most 4
  a second). An HTTP 429 or 503 stops the whole download ("the wiki asked to slow down"). A full download is about
  4,700 requests (324 pages, about 4,300 pictures). One measured run on 2026-12-04 (a playtest of the client, not kept
  in the repository) took 26 minutes and wrote 324 pages and 3,989 pictures, 83 MB.
- **Off the main thread.** The download, the conversion and the picture encoding run on the thread pool; the window
  only reads the progress each frame. Leaving the game cancels a download.
- **The cache** is `user://guidebook/wiki/` (the client's user data folder): `index.json`, `pages/*.json` and
  `images/`, the same files the window reads. A download is written to `user://guidebook/download/` and takes the
  earlier one's place only once all of it is written; a failed or cancelled download leaves the earlier one as it was,
  a Cancel while the guidebook is being written included (Cancel is checked before each page is built and written and
  once more before the swap). The swap moves `wiki/` to `wiki-old/` and `download/` to `wiki/`; if the game stops
  in the middle of it, `wiki-old/` is left and the next download removes it.
- **Downloaded content is untrusted.**
  - HTTPS to `wiki.tgstation13.org` only (its default port, no user name): every address, the API's thumbnail
    addresses included, is checked before the request; a redirect is followed (at most 3) only when it stays on that
    host over HTTPS, and one off it is refused.
  - Size caps: 1 MiB for an `action=query` answer, 4 MiB for a page (`action=parse`; the largest page is about
    0.7 MB), 8 MiB for a picture, 256 MiB for the whole download (the measured run wrote 83 MB); at most 8,000 pictures. A
    request times out after 30 s, its body included (a server that sends the headers and then stalls fails that
    request as timed out; the player's Cancel still cancels the whole download).
  - The JSON is read defensively (a field of the wrong kind is as good as missing; titles of at most 255 characters
    with no line breaks); the HTML parser nests at most 128 elements deep and the page's image sizes are capped at
    4,096 px. A table is laid out only within 5,000 rows, 100 columns and 50,000 drawn cells (its spans counted), and a
    page's tables together within 200,000 cells; a table over a cap is written as text, row by row (the largest table
    of the kept pages measured 2,421 rows, 25 columns, 8,052 cells). Each page is converted once inside its own
    try, so a page the converter cannot read is skipped and named like any other. The conversion is linear in a page's
    size: a list's check for content looks at each element once, and a link's anchor is looked up in a set of the
    target page's anchors built once per page.
  - Links resolve only to `gb:` pages of the guidebook; everything else is text. The text is escaped for BBCode.
  - File names are made from titles by keeping letters, digits, ".", "_" and "-" (at most 100 characters, never "."
    or "..", never a Windows device name such as CON or NUL; making a made name safe again changes nothing), so nothing can name a path outside the cache folder;
    the window reads a picture only through `GuidebookImages.FileOf` (the cache's `images/`, a plain file name) and
    `GuidebookData.Load` refuses an index whose page files are not plain names.
  - A picture's header is read before anything decodes it (PNG, GIF, JPEG or WebP, each side at most 4,096 px); a
    picture that fails to download, is too large, is not a picture or fails to decode is skipped. A page that fails is
    skipped and named in the panel; the download stops only when the wiki cannot be reached, asks to slow down, the
    total cap is passed, or no page could be read.
  - A cache that cannot be read (damaged on disk: a page or field missing or null) leaves the game's own pages and says
    so in the panel; the downloaded part and its search index are made together, and any failure of them falls back
    to the game's own pages.

## The window (the contributor's mockup)

- Opened from the Esc menu's "Guidebook" button; no key. A normal game window (moved, resized, remembered), the
  pointer freed while it is open.
- Left: a search box (opens the search), the contents tree in groups (Guides, Jobs, Game modes and antagonists,
  Chemistry, Species, Objects, Locations, More, the generated pages under "This game"), the open page highlighted,
  and the "/tg/station wiki" panel under it.
- Middle: the page, its title, its group and its last wiki edit; links open pages, Back returns.
- Right: "On this page", the page's sections; a click scrolls there.
- Foot: the page's source and licence line.
- Colours from the interface theme.

## The search (Ctrl+K inside the window, or the search box)

- A palette over the window: as the player types, results come at once, ranked: page titles first, then the wiki's
  redirects as aliases ("SM" finds the Supermatter), section headings, then the text; section-level results that open
  the page at that section; at most two results per page; the matching words marked in a short excerpt.
- Typos tolerated in longer words, prefixes match, common English words ignored ("how do I arrest someone" finds
  Space Law's arresting procedure), old pages ranked down.
- Keyboard: up and down choose, Enter opens, Esc closes. An empty search shows a few suggestions.
- Engine-free search code with unit tests (the same behaviour as the mockup's MiniSearch settings: field boosts title
  10, aliases 7, page title 4, heading 3, text 1; fuzziness 0.2 from 5 letters; prefix from 3 letters; AND, then OR
  when AND finds nothing).

## Proof

- Unit tests (no network: `WikiClient` takes an `HttpMessageHandler`, and the tests answer from `WikiFixture`, a few
  API answers in the real wiki's shape written as test data with words of their own): the converter (cleaning, link
  resolving, the attribution line, tables over the caps written as text, deeply nested HTML, huge image sizes), the
  download end to end (groups, aliases, links only to guidebook pages, pictures in the cache folder, the station map
  and bad pictures left out, missing, too large, unreadable and stalled pages skipped and reported), the sanitising
  (the pinned host, redirects off it refused, the size caps, a body that stalls after its headers timing out, file
  names that climb, name a device or are made safe twice, a cache with missing fields, pages of thousands of headings
  and links or deeply nested lists converting in linear time, a picture with no thumbnail never fetched), the politeness (the User-Agent, thumbnails only, two requests in flight, the
  spacing), a failed, stopped or cancelled download leaving the earlier one (a Cancel while writing, byte for byte), the search (ranking rules on made-up
  pages and a downloaded fixture), the generated pages, and that neither the repository nor the export carries the
  wiki.
- A gameplay test (`Integration/GuidebookGameplayTests`): a player joins a real server and gets tg's escape menu;
  the guidebook is opened through `GuidebookWiki`, the code the window runs (its load, its panel, its download and the
  reload after it): the game's own pages and the "Download the wiki" panel first, then the download's progress, then
  the wiki's pages in the contents, searched and linked, and a cancelled download. The Godot scene code it cannot drive
  (the Esc menu's Guidebook row, GameScene holding the keys while the window is open, drawing, the pictures' Godot
  decoding) is named in its summary.
- Screenshots of the panel before, during and after a real download go in the pull request's description.
