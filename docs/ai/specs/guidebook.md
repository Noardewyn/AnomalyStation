# In-game guidebook (asked for by the contributor, 2026-12-03)

ROADMAP stage 12 ("An in-game tutorial and knowledge base"). Its own pull request. The layout was chosen by the
contributor from a working mockup built from the real wiki (the window, the contents tree, the sections column and the
search palette).

## Content: the /tg/station wiki in its own words

- The text is the /tg/station wiki's (wiki.tgstation13.org), word for word, formatted for the game: the wiki's rendered
  pages (templates expanded) cleaned of the wiki's own styles, scripts and edit links, its tables kept, its links between
  pages kept as guidebook links (redirects resolved), links to pages that are not in the guidebook shown as plain text.
  A table is tidied when drawn: columns empty in every row are dropped and a row with a single filled cell is shown
  below the table as a line of its own (the wiki's wide navigation boxes are otherwise unreadable in the window); the
  folder's `LICENSE` lists this among the changes made.
- **Licence.** The wiki is CC BY-NC-SA 4.0. That is non-commercial, which `CONTRIBUTING.md` and D35 do not accept for
  shipped content; the contributor chose to use it as is for now, since a Steam release is far off, and to say so in
  the pull request so the owner decides. The text and the wiki's images therefore live in a folder of their own with
  its own `LICENSE` (CC BY-NC-SA 4.0, the source, the scrape date) apart from the AGPL code and the CC BY-SA assets;
  every page names its wiki page and the licence at its foot (attribution, BY); the folder is listed in `CREDITS.md`.
  No other file may copy from it.
- **Which pages:** 324 of the wiki's 529 pages with text, as chosen in `tg-wiki-dump/curation.json` (outside the
  repository): dropped are blank pages, pages about the wiki or tg's servers and community, tg's coding guides, joke
  pages, content tg removed, what this port does not have, another game's pages, tg's server rules (the project's
  own rules can come later) and the pages that teach tg's 2D interface (HUD, Keyboard Shortcuts, Combat Mode, Starter
  guide, Frequently Asked Questions, What is SS13). Space Law stays.
- **Images:** the wiki's images the kept pages show (`tg-wiki-dump/images/`, 4,508 files, 176 MB as downloaded), in
  their place, pixel-art kept sharp (no smoothing). To keep the repository small (the contributor, 2026-12-03:
  "reduce guidebook image sizes"): the full-size station map images (whole stations, 1,000 px or more on each side) are
  all left out, the port's maps included, since the game has its own minimap; smaller maps of one department, such as
  the job pages' area maps, are kept like any other image; every other image is scaled down to at most 1,024 px on its long side (nearest-neighbour
  for pixel art, smooth for screenshots and photos); sprites and pixel art are saved as optimised PNG, screenshots and
  photos (the large and mid-size images) as lossy WebP at quality 0.8, which Godot reads and the repository already
  ships (PNG alone measured 67.9 MiB at 1,024 px); an animated GIF keeps its first frame, since Godot does not load
  GIF; the target is at most about 25 MB of images (with the pages' text the folder is about 30 MB). Where an image was left out, the page shows
  nothing in its place. The wiki records no licence per image; the wiki's CC BY-NC-SA 4.0 covers them in the same
  folder. The client reads the folder's files itself, as it reads tg's icons and sounds: the folder is `.gdignore`'d
  (Godot imports none of the pictures, no `.import` files) and a build copies it beside the executable
  (`godot/tools/export-common.sh`); like the other non-commercial assets (D345), a build made with `ANOMALY_SKIP_NC=1`
  leaves the folder out, and the guidebook then says it is not included.
- **The port's own features:** pages generated from the game's own data, no prose written for them: the controls
  (every action and its key as the player has bound it, read from the keybindings at the moment the page opens; the
  page names the control preset the keys match, "SS14-style" (`KeyBindings.Defaults`) or "Classic tg"
  (`KeyBindings.ClassicTg`), DV720, and marks keys the player changed from it), the
  maps (read from the client's own `maps/map_jsons`, the folder the server's map vote reads: no message tells the
  client the server's list, so a server with other maps than the client's install is not reflected), and the settings (each option's name and range as the Settings window has them). Their
  titles name what they list. They are marked as the game's own, not the wiki's.

## The window (the contributor's mockup)

- Opened from the Esc menu's "Guidebook" button; no key. A normal game window (moved, resized, remembered), the
  pointer freed while it is open.
- Left: a search box (opens the search) and the contents tree in groups (Guides, Jobs, Game modes and antagonists,
  Chemistry, Species, Objects, Locations, More, the generated pages under "This game"), the open page highlighted.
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

- Unit tests: the content pipeline (cleaning, link resolving, the licence line on every page), the search (ranking
  examples from the mockup: "suprmatter setup" and "how do i arrest someone" put the expected pages first; typos;
  aliases; stopwords), the generated pages (they list exactly the game's keybindings and maps).
- Screenshots: the window on a wiki page with images, the search with results, a generated page.
