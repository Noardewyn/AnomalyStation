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

- **Never at startup; the text at once, the pictures when read.** The game contacts the wiki only when the player
  asks, in two steps. "Get guides from the wiki" (drawn in the theme's accent so it is seen) downloads the list of
  guides (titles, groups, last edits, redirects) and then the text of every guide, with a progress bar ("Downloading
  12 of 324 guides") and Cancel; the guidebook loads again with every guide's text, so the search finds words in any
  guide at once. Pictures are not downloaded then: a guide with pictures not on disk shows a line ("3 pictures of this
  guide are not downloaded yet") and "Download pictures" above its text; pressed, that page is read again and its
  pictures are downloaded, with a progress bar and Cancel on the page, and the guidebook loads again with them. A
  guide whose text failed shows "Download this guide", which does the same. Everything downloaded stays on disk and
  is used from then on. One download at a time. Until the guides are fetched, the guidebook has only the game's own
  pages. The Esc menu's Guidebook button stays as it is. (The owner, 2026-12-05: the earlier one-button download of
  every page and picture took about 26 minutes, so pictures come per page; 2026-12-11: the text of every guide comes
  with the list, for the search.)
- **The panel** (in the guidebook's style, under the contents): before the download, "/tg/station wiki" and "Get
  guides from the wiki"; while downloading, a progress bar and Cancel; errors in the panel itself ("The download
  failed: ..."); once downloaded, how many guides and the day, "Update the guides", the guides left out (titles the
  wiki does not have, guides that failed) and "Delete the wiki". Update downloads again only the guides that are new
  or whose last edit on the wiki changed; the others keep their file, pictures included (a guide downloaded again
  takes its pictures already on disk). "Delete the wiki" asks first ("Press again to delete": it deletes every guide
  and picture downloaded from the wiki) and then deletes the whole `wiki/` folder; the guidebook loads again with the
  game's own pages. A page's own errors show on the page.
- **Polite to the wiki.** The MediaWiki API only (`api.php`): the list is `action=query` with
  `prop=revisions|redirects|categories` (50 titles a request, about 7 requests for 324 titles); a guide's text is
  `action=parse` (`prop=text|categories`, one request a guide, about 3 minutes for all of them at this pace); a
  page's pictures are its `action=parse` again, then `action=query&prop=imageinfo` with `iiurlwidth=1024&iiurlheight=1024`
  for its pictures' thumbnails (50 a request), then the thumbnails themselves. A generic User-Agent,
  `AnomalyStation-Guidebook/1.0`, with nothing about the player or the project's people. At most 2 requests in flight
  and their starts at least 250 ms apart (at most 4 a second). An HTTP 429 or 503 stops the download ("the wiki asked
  to slow down").
- **Off the main thread.** The download, the conversion and the picture encoding run on the thread pool; the window
  only reads the progress each frame. Leaving the game cancels a download.
- **The cache** is `user://guidebook/wiki/` (the client's user data folder): `index.json` (the list, with the
  redirects, so a page downloaded later resolves its links and aliases), `pages/*.json` (the pages downloaded so far, each
  with how many of its pictures are not downloaded yet; a listed page with no file is not downloaded) and `images/`, the same files the window reads. Each file is written
  beside its place (`.part`) and moved there whole, and Cancel is checked once more before that move, so a failed or
  cancelled download leaves the earlier file as it was. Pictures of all pages share `images/`; each file's name ends
  in a short hash of the picture's exact wiki name, so two pictures never share a file (not even names that differ only in case),
  and a picture shown on two pages is downloaded once. A link's
  anchor is matched when it is followed (as written, its legacy decoding, or another case), since the page it names
  may be downloaded later.
- **Downloaded content is untrusted.**
  - HTTPS to `wiki.tgstation13.org` only (its default port, no user name): every address, the API's thumbnail
    addresses included, is checked before the request; a redirect is followed (at most 3) only when it stays on that
    host over HTTPS, and one off it is refused.
  - Size caps: 1 MiB for an `action=query` answer, 4 MiB for a page (`action=parse`; the largest page is about
    0.7 MB), 8 MiB for a picture, 256 MiB for one download; at most 8,000 pictures. A
    request times out after 30 s, its body included (a server that sends the headers and then stalls fails that
    request as timed out; the player's Cancel still cancels the whole download).
  - The JSON is read defensively (a field of the wrong kind is as good as missing; titles of at most 255 characters
    with no line breaks); the HTML parser nests at most 128 elements deep and the page's image sizes are capped at
    4,096 px. A table is laid out only within 5,000 rows, 100 columns and 50,000 drawn cells (its spans counted), and a
    page's tables together within 200,000 cells; a table over a cap is written as text, row by row (the largest table
    of the kept pages measured 2,421 rows, 25 columns, 8,052 cells). Each page is converted once inside its own
    try, so a page the converter cannot read fails its download and says why on the page. The conversion is linear in a page's
    size: a list's check for content looks at each element once, and a link's anchor is looked up in a set of the
    target page's anchors built once per page.
  - Links resolve only to `gb:` pages of the guidebook; everything else is text. The text is escaped for BBCode.
  - File names are made from titles by keeping letters, digits, ".", "_" and "-" (at most 100 characters, never "."
    or "..", never a Windows device name such as CON or NUL; making a made name safe again changes nothing), so nothing can name a path outside the cache folder;
    the window reads a picture only through `GuidebookImages.FileOf` (the cache's `images/`, a plain file name) and
    `GuidebookData.Load` refuses an index whose page files are not plain names.
  - A picture's header is read before anything decodes it (PNG, GIF, JPEG or WebP, each side at most 4,096 px); a
    picture that fails to download, is too large, is not a picture or fails to decode is skipped. A page that fails
    says why on the page; the list's download stops when the wiki cannot be reached, asks to slow down, or has none of
    the listed pages.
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
  the guidebook is opened through `GuidebookWiki`, the code the window runs (its load, its panel, a page's Download and the
  reload after each): the game's own pages and "Get guides from the wiki" first, then the list in the contents,
  a page's Download with its progress, then its text searched and linked, and a cancelled download. The Godot scene code it cannot drive
  (the Esc menu's Guidebook row, GameScene holding the keys while the window is open, drawing, the pictures' Godot
  decoding) is named in its summary.
- Screenshots of the panel before, during and after a real download go in the pull request's description.

## Reading aids and the formatting check (a follow-up pull request, stacked on the download one)

Asked for after a playtest of the downloaded guidebook: "an in-page search, for the drinks it would be useful", "some
tables are formatted poorly like the chemistry medicine table", "make sure there are no other formatting errors too",
and a few comforts for reading. Everything below is new; the sections above are unchanged by it.

### Find in the page (Ctrl+F)

- Ctrl+F while the guidebook window has focus opens a find bar at the top of the page pane: a text box, "N of M",
  previous and next buttons and a close button. Esc closes the bar first, then (as before) the window. Ctrl+K stays the
  search of the whole guidebook. The bar stays open when another page opens and searches that page again, its current
  match the first one at or after the section the page opened at.
- Matching (`GuidebookFind`, engine-free): plain text, case-insensitive, over the page as it is drawn (each section's
  heading, then its text after the table tidying), text in tables and lists included, tags and pictures not; a match
  never runs from one line or table cell into the next. Every match is marked (pale yellow), the current one stronger
  (orange), and the page scrolls to put it a third of the way down: its paragraph's place in the label, and inside a
  paragraph of many lines (a whole table is one paragraph of the label) as far into it as the match is into its text.
  At most 2,000 matches are kept ("2000+"); a query is at most 200 characters.
- Keys in the box: Enter or Down next, Shift+Enter or Up previous; both wrap. Enter right after typing shows the
  query's current match first.
- Speed: each page's plain text is made once when it opens (20 to 40 ms on the largest page, Guide to food, 422,000
  characters of BBCode); a query is one scan of it (under 1 to 2 ms there; `GuidebookAuditBench.Find_on_the_largest_page`,
  Release). Marking needs the label to lay the page out
  again, which is Godot's cost (measured on this PC: about 0.45 to 0.6 s for Guide to drinks, 0.9 to 1.7 s for Guide to
  food, about what opening those pages costs), so it never happens per key: the count updates at once, the page is
  marked when typing pauses for 150 ms, and steps through the matches are drawn when they pause for 60 ms.
  shortcut: the whole page is laid out again for each mark; drawing only the sections that changed would need a label
  per section.

### Tables

- A list inside a table cell is written as lines with a bullet ("•", "1.", a list inside it indented with "◦"), the
  bullet joined to its text by a no-break space. Godot measured a list in a cell at its full unwrapped width, so one
  long list item made its column as wide as the item and squeezed every other column to a letter or less (the
  chemistry tables, the location pages' navigation boxes). Drawn tables are tidied so on every page, a download made
  before this included.
- A short table (at most 3 rows after tidying, such as a navigation box of eight lists) whose columns cannot fit their
  longest words or pictures in the page at the window's default size (766 px, an average character 8 px) is cut into
  groups of columns that do, drawn one under the other, each column with its heading; each group is tidied by the same
  rules (a row empty in its columns goes), so tidying the result again changes nothing. A longer table is left whole:
  cutting it would part a row's cells.
- The wiki's tooltips (`<span class="tooltip">` with a `tooltiptext` div, which the wiki shows only while the pointer
  is over it) are left out by the converter. The chemistry pages put each ingredient's own recipe there, nested, so a
  formula was buried under the recipes of its ingredients. A page downloaded before the change keeps the old layout.
- The caps on tables (rows, columns, cells, cells per page) and the linear conversion are unchanged.

### Links to a table row

A wiki link to an anchor that is no section (a reagent's row, `Chemistry/Medicines#Libital`) opened the page's top.
The window now looks for the anchor's words in the page (`GuidebookFind.FindAnchor`: best where they start a line or
a table cell as a whole word, then at a line's start, then as a whole word, then anywhere) and scrolls there. 8,881
such links in the downloaded pages; 411 are left whose words their page does not have (the wiki's own dead anchors:
renamed sections, links to other pages' sections), which open the page's top as before.

### Formatting check (`GuidebookAudit`)

- Every page as the window draws it, checked for: wiki or HTML markup left in the text (`{{`, `}}`, `[[`, `]]`, the
  tags of the elements a wiki page uses, undecoded entities, magic words such as `__TOC__`; not in code blocks, which
  show markup on purpose), empty headings, headings with nothing under them, tables wider than the page at the default
  size, drawn tables with an empty column or row, pictures not in the download, links to pages the guidebook does not
  have, links to anchors neither a section nor the page's words, lists nested less deeply than in the HTML, and two or
  more blank lines in a row.
- A unit test runs it on the fixture download (no defect but its left-out station map's empty Map section) and on a
  made-up page with each defect. A measurement (`GuidebookAuditBench`, `ANOMALY_BENCH=1`) runs it on a real download
  on disk, and on the same pages converted again from a local copy of their HTML (no network).
- Measured on the download of 2026-12-04 (324 pages; before, then after this change), the window's drawn form of the
  cached pages (`GuidebookAuditBench.Formatting_of_the_download_on_disk`; the same pages converted again from their
  HTML give the same before counts and 22 wide tables and 398 anchors after):

  | Defect | Before | After |
  |---|---|---|
  | Markup left | 18 | 18 |
  | Empty heading | 0 | 0 |
  | Heading with nothing under it | 8 | 8 |
  | Table wider than the page | 582 | 23 |
  | Empty table column or row | 0 | 0 |
  | Missing picture | 0 | 0 |
  | Link to a page not in the guidebook | 0 | 0 |
  | Link to an anchor that leads nowhere | 8,881 | 411 |
  | Lists flattened | 0 | 0 |
  | Doubled blank lines | 0 | 0 |

  Also left out now: 2,890 tooltips on 49 pages (the chemistry, food and drinks pages most), after a new download.
  What is left is the wiki's own: the markup is the pages' words ("Paper Markdown" teaches `<center>` outside its code
  blocks, a broken `[[File:...]]` on Bitrunning Den shows on the wiki too, placeholders such as `<station name>` are
  not counted), the eight headings are empty on the wiki, the 23 wide tables are data tables of 7 to 19 columns whose
  longest words need up to 10 % more than the default width (a word is cut where it does not fit; a wider window fits
  most), and the 411 anchors are named above.

### Reading comfort

- **History:** Forward beside Back. Alt+Left and Alt+Right, and the mouse's back and forward side buttons while the
  pointer is over the window, go back and forward. Opening another page clears Forward. Both lists keep 100 pages.
- **Text size:** Ctrl with the mouse wheel over the page, Ctrl+= and Ctrl+- (and the keypad's + and -) change the page
  text's size in steps of 10 % from 70 % to 200 %; Ctrl+0 sets it back to 100 %. Headings scale with it. The page is
  laid out again once the keys pause for 120 ms, keeping the line at the top of the view.
- **Where you were:** the window reopens at the page and line it was left at, also after a restart: the place is saved
  when the window closes and when the game is left with it open.
- **Bookmarks:** a star beside the page's title bookmarks it or takes the bookmark away; a "Bookmarks" group atop the
  contents lists the bookmarked pages and is hidden when there are none.
- **Pictures twice their size:** every picture is drawn on the page at twice its size (`GuidebookImages.PageSize`), at
  most the page's width; pixel art stays sharp, screenshots (WebP) are enlarged smoothly; tables make room for them.
- **Bigger pictures:** a click on a picture that is not inside a link shows it over the window as large as fits nine
  tenths of the window (less the caption's line), its shape kept (`GuidebookImages.ViewSize`): pixel art (a PNG of at
  most 256 px on its long side) grows by a whole number and is drawn without smoothing, so its pixels stay sharp; a
  photo or screenshot (kept as WebP) or a larger picture is scaled smoothly; a picture larger than the window is made
  smaller. It fits again when the window is resized. A click or Esc closes it.
- The guidebook still has no key of its own: the Esc menu's Guidebook button is the only way in.
- Kept in the options file as `guidebook.text_size`, `guidebook.last_page`, `guidebook.last_line` and
  `guidebook.bookmarks` (titles joined by "|", which no wiki title has; at most 200, each at most 255 characters with
  no line breaks); a default writes no line, so `options_version` stays 7. A wrong value is refused and named like
  any other option's.

### Shots

`ANOMALY_SHOT_GUIDEBOOK=Title[#Anchor]` opens the window at that page once it has loaded (with `--fake-server` and
`--screenshot-after`); `ANOMALY_SHOT_GUIDEBOOK_ROOT=DIR` reads the downloaded wiki from `DIR/wiki` instead of the user
data folder (a converted copy to compare); `ANOMALY_SHOT_GUIDEBOOK_FIND=TEXT` opens the find bar with that text and
`ANOMALY_SHOT_GUIDEBOOK_FIND_NEXT=N` steps N matches on; `ANOMALY_SHOT_GUIDEBOOK_PICTURE=N` shows the page's Nth
clickable picture. Bookmarks and the text size come from `--option=guidebook.NAME=VALUE`. A shot prints the page's
build and layout times and never downloads anything.

### Proof

- Unit tests: `GuidebookFindTests` (matching, wrapping, marks nested in tags, places, the cap, loose anchors),
  `GuidebookFormattingTests` (tooltips left out, lists in cells as bullets, short wide tables cut into column groups,
  each defect found, the fixture download clean), `GuidebookReadingTests` (Forward, loose anchors, text size steps
  and keys, bookmarks, the options file, clickable pictures). The fixture's Chemist page has a reagent table with a
  tooltip, a list in a cell and a row anchor.
- Screenshots of the real client on the real download, before and after (the medicine and drinks tables, a navigation
  box), the find bar, the bookmarks group and a picture shown larger, go in the pull request's description.
