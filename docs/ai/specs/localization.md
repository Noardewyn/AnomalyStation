# Localization: research and plan (Russian first)

Status: research done on 2026-12-06, nothing implemented. This document is the brief for the work: read it whole
before starting, then work stage by stage. Decisions it builds on: D17 (English is the base, Russian second), D75
(the client localizes; the server sends keys and parameters; players' own lines stay as written), D95 item 6
(`I18n.T` on player-visible text), D368 (the Russian guidebook is BandaStation's wiki), D35 and `CONTRIBUTING.md` (no non-commercial content is shipped).

The goal is a full, good-quality Russian translation of everything a player reads: game messages, names and
descriptions, the interface, tg's string files and the guidebook. The same machinery must take any other language
later.

## 1. Summary

- The core is half prepared: 27,255 player-visible texts are already marked with `I18n.T`, and the English text is
  the key, so core logic and the tests do not change. Nothing else exists: no delivery of templates to the client,
  no translation tables, no language option, no Cyrillic in the pixel fonts, no Russian grammar.
- One reusable human translation fits: **BandaStation** (SS220's fork of tg, AGPL v3 like our code). It covers about
  60% of the most-seen text with proper Russian grammar, and far less of the long tail. Every other Russian server
  either runs another codebase or plays in English.
- No human translation of the rest exists anywhere. The rest is a machine draft with BandaStation's names as the
  glossary, followed by human review.
- Size: about 85,000 strings, about 600,000 words.

## 2. What the game has today

Measured in this repository on 2026-12-06 (regex counts, so close but not exact).

| Text | Where | Amount | Marked for translation |
|---|---|---|---|
| Game messages | `src/Core/Tg`, `I18n.T(template, args)` | 27,255 calls, 21,062 unique templates, about 153,000 words | yes |
| of which without arguments | same | 14,116 calls, 11,457 unique templates, about 79,000 words | yes |
| Object names (type defaults) | `src/Core/Tg/Generated/Types` | 23,839 unique, about 110,000 words | no (data keyed by type and var) |
| Object descriptions | same | 13,502 unique, about 224,000 words | no |
| tg's string files | `../tgstation/strings`, read by `TgStrings.cs` | about 66,000 words (much of it name lists) | no |
| tgui windows | `godot/scripts/Shared/Tgui/Interfaces`, `godot/scripts/Hud/Tgui` (372 files) | about 3,500 strings, 11,500 words | no |
| The client's own interface | the rest of `godot/scripts` | about 3,300 strings, 16,000 words | about 40 calls |
| Guidebook | 324 pages of the /tg/station wiki, downloaded on the player's machine | not shipped | no |
| Map text | area names and names set in the maps | small | no |

Facts the plan rests on:

- `I18n.T` (`src/Core/DmShim/I18n.cs`) returns the plain English string of `Dm.text`. The template and arguments are
  lost at that point. `docs/ai/specs/presentation-seam.md` section 3 and `translation-rules.md` 5.3 leave the
  delivery to the client open.
- Messages leave the core through `IMessageSink` (`Chat`, `Output`, `Balloon`; the server's side is in
  `src/Server/ServerHost.World.cs`). The `span_*` helpers (`src/Core/Tg/Generated/Defines/__DEFINES/span.g.cs`) wrap
  text in HTML by string concatenation.
- The client references the core library (it already calls `Anomaly.Core.DmShim.I18n.T`), so both sides can share
  code and tables.
- Some client code compares English labels sent by the server (`InteractToSit`, `KeyChips`). Internal comparisons
  must keep using the English key; only the drawn text is translated.
- The client does not use Godot's translation system (`Tr`, `TranslationServer`) anywhere.
- None of tg's five pixel fonts in `godot/assets/tg/fonts` has Cyrillic letters (checked in their character maps):
  Grand9K Pixel, Pixellari, SpessFont, TinyUnicode, VCR OSD Mono. Runechat, balloon alerts and tooltips drawn with
  them cannot show Russian.
- Text to speech, speech to text and the chat translator already handle Russian (D307, D363). The chat translator's
  glossary of SS13 terms is in `godot/scripts/Shared/Speech/ChatTranslation.cs`.
- tg's library books are written by players and stored in the server database: there is no shipped book text.
  Manuals open wiki pages, which is the guidebook.

## 3. Russian translations that exist

Sampled on 2026-12-06 through the GitHub API: the share of phrase-like string literals containing Cyrillic in 17 of
the most-seen files (human examine, item attacks, carbon defense, surgery, tables, living, atom examine, cups, crew
monitor, APC, clothing, medical stacks, tips and others). Files a codebase does not have are skipped.

| Codebase | Base | Russian in the sample | Licence | Use for us |
|---|---|---|---|---|
| `ss220club/BandaStation` (SS220) | tg; merged with upstream at `b75599a478` (2026-11-10), 4,026 commits ahead | 60% (813 of 1,345) | AGPL-3.0 code, CC BY-SA 3.0 assets | the base of our translation |
| `ss220-space/Paradise` (SS1984, formerly SS220 Paradise) | Paradise | 74% | AGPL-3.0 | glossary and style reference only: its English does not match tg's |
| `BlueMoon-Labs/MOLOT-BlueMoon-Station` | old tg lineage (SPLURT) | 56% | not checked | none: half-translated lines ("is hitting себя with"), old base |
| `Fluffy-Frontier/FluffySTG` | tg (through Nova) | 0% | AGPL-3.0 | none: the game text is English |
| `TauCetiStation/TauCetiClassic` | its own old codebase | 16% | AGPL-3.0 | none |

The live BYOND hub at the time (night in Moscow) listed BlueMoon, an SS220 server, Fluffy Frontier and SS1984
Paradise as the largest Russian SS13 servers.

### BandaStation in detail

- **Text in place.** Russian replaces the English literals inside tg's own files. There are no translation tables
  for messages, so pairs of English and Russian come from comparing each file with upstream tg.
- **Names with grammar.** `modular_bandastation/translations/public/ru_names/*.toml`: 4,422 files, about 1.6 MB,
  each keyed by the English name and giving the six cases and the gender:

  ```toml
  ["'Asimov' Core AI Module"]
  nominative = "плата основных законов ИИ 'Азимов'"
  genitive = "платы основных законов ИИ 'Азимов'"
  dative = "плате основных законов ИИ 'Азимов'"
  accusative = "плату основных законов ИИ 'Азимов'"
  instrumental = "платой основных законов ИИ 'Азимов'"
  prepositional = "плате основных законов ИИ 'Азимов'"
  gender = "female"
  ```

- **Grammar helpers in messages.** `[src.declent_ru(ACCUSATIVE)]` picks a case of a name
  (`translations/code/ru_names/ru_name_base.dm`); `translations/code/pronouns.dm` has the gender and number helpers
  (words chosen by gender, word forms chosen by a number). Other files there cover emotes (`ru_emotes.toml`), verbs,
  security levels, say-mode keys for the Russian keyboard layout and body parts.
- **Fonts.** `interface/fonts` has Cyrillic versions of tg's pixel fonts: `Grand9K_Pixel_Rus.ttf`,
  `SpessFontRus.ttf`, `TinyUnicodeRus.ttf`, `PixCyrillic.ttf`.
- **Coverage is uneven.** In a random sample of 45 code files, 10 had any Russian and 36% of phrase literals were
  Russian. The most-played systems are translated; the long tail is not. tgui windows are partly translated (the
  sample could not measure them: their text is mostly JSX, not string literals). `strings/` is about half done.
- **Wiki.** `https://bs.ss220.club`: MediaWiki 1.43 with its API open, 377 articles, and **no licence declared**
  (the API's `rightsinfo` is empty).

### Licences

- BandaStation's code, with the Russian text in it, is AGPL-3.0: the same licence as this repository's code.
  Commercial use is allowed. The text we take stays AGPL-3.0 and is credited in `CREDITS.md`.
- The `.toml` name files are part of that repository and carry no separate notice; treat them as AGPL-3.0 with the
  code. Ask SS220 to confirm if in doubt (open question 3).
- The Russian fonts: the licence of each file is **not checked**. Check before shipping; otherwise use an openly
  licensed pixel font with Cyrillic.
- Neither wiki can be shipped: tg's is CC BY-NC-SA 4.0, BandaStation's has no licence. The guidebook's rule stands
  (`docs/ai/specs/guidebook.md`): nothing of a wiki is in the repository or a build.

## 4. Design

### 4.1 Principles

1. **English stays the key.** The core keeps producing English. Translation is a lookup done on the client, at the
   point where text is drawn. Tests that compare English text do not change.
2. **Missing translation means English**, never an error or an empty string.
3. **Translations are data, not code**: one folder per language, loaded at start, so a language can be added without
   touching code.
4. **The language is the client's own setting.** Players with different languages share a round.
5. **What players write is never translated here**: say, radio, OOC, paper, names of characters, labels. That is the
   chat translator's job (D319, D363).

### 4.2 Translation data

A folder `godot/assets/locale/<code>/` (for Russian `ru`), in gettext PO format: Godot loads PO natively, and
Weblate, Poedit and every translation tool read it. One file per domain keeps reviews manageable:

| File | Key (`msgid`) | Content |
|---|---|---|
| `messages.po` | the `I18n.T` template, exactly as in the code | game messages |
| `names.toml` | the English name | six cases and gender, BandaStation's format unchanged |
| `descriptions.po` | the English description | object descriptions |
| `ui.po` | the English string | the client's interface and the tgui windows |
| `strings/` | the same file names as tg's `strings/` | translated string files |

Context (`msgctxt`) is used only where one English string needs two translations.

The English side is generated, never typed by hand: a tool (`tools/Anomaly.Tools.Locale`, stage 2) scans the code
and writes the `.pot` templates, so a new message appears as untranslated the day it is added. A test fails when a
`.po` holds a key the code no longer has in large numbers (drift report, not a hard gate for single keys).

### 4.3 Russian template syntax

A Russian template names its arguments by position, because word order changes, and asks for a grammatical form:

| Form | Meaning | Example |
|---|---|---|
| `[1]` | argument 1 as is (nominative for a name) | `[1] открывается.` |
| `[1:gen]`, `:dat`, `:acc`, `:ins`, `:pre` | the name in that case | `Вы начинаете вскрывать [1:acc] с помощью [2:gen]...` |
| `[1:Acc]` (capital) | the same, first letter capitalized | sentence starts |
| `[1?он\|она\|оно\|они]` | a word chosen by the gender of argument 1 | `[1] ударил[1?\|а\|о\|и] [2:acc]` |
| `[1#лист\|листа\|листов]` | a word form chosen by the number in argument 1 | `[1] [1#лист\|листа\|листов] металла` |

This covers what BandaStation's helpers express (`declent_ru`, the gender and number helpers), so its text converts
mechanically. A template without positions (`[]`) takes the arguments in order, as English does.

The name of an argument is looked up in `names.toml` by its English name. A name that is not there (a player's
name, a renamed object) is used unchanged in every case, as BandaStation does.

### 4.4 Delivery to the client

Two levels, so that half of the text works before the protocol changes.

**Level 1, whole-string lookup, no protocol change.** The client looks the received English text up as a key:

- Object names and descriptions (type defaults travel as plain English text): `names.toml`, `descriptions.po`.
- The 14,116 `I18n.T` calls without arguments (52% of all calls): the text of each HTML text node of a chat line, a
  balloon alert, a tooltip, a radial entry and a context hint is looked up in `messages.po`.
- Everything in the interface: `ui.po`.

**Level 2, templates with arguments, a protocol change.** The 13,139 calls with arguments need the template and its
arguments on the client. The design, following the "provenance table" option that `translation-rules.md` 5.3 names:

- `I18n.T` records, for the string instance it returns, the template and the arguments (a
  `ConditionalWeakTable<string, ...>`, so nothing is kept alive and the returned value is still a plain `string`).
- The `span_*` helpers and the few other wrappers that build a new string around one text record that they wrap it,
  so the record survives the HTML.
- At the sink (`IMessageSink.Chat`, `Balloon`, and the replicated `name` / `desc` / `maptext` of an atom) the server
  looks the record up and sends it beside the English text: template, and for each argument either nested text with
  its own record, a number, or an atom as (English name, gender, proper or not).
- The client renders the Russian template from the record. A line without a record (text built by `+`, by lists, by
  code that is not marked) arrives as English and falls back to level 1's lookup, then to English.
- A dev counter reports the share of delivered lines that had a record, by call site, so the unmarked tail can be
  worked down by frequency instead of guessed.

The wire protocol version rises once, when level 2 lands (a release follows, ANOMVER01).

Before building level 2, measure on a played round what share of delivered chat lines and balloons level 1 already
covers, and how many lines lose their record to plain concatenation. That number decides how far to push the
records versus rewriting hot concatenations to `I18n.T`.

### 4.5 The interface

Use Godot's own translation system: load `ui.po` into `TranslationServer`, set the locale from the option. A
`Control` translates its `Text` automatically when a translation with that key exists, so static labels need no code
change. Strings built in code go through `Tr(...)`; the existing `I18n.T` calls in the client become that. Code
that compares an English label from the server keeps comparing the English key.

The tgui windows draw labels from their C# files and data from the server; both end in a `Control`'s text, so the
same lookup applies. Check the kit's own drawing paths (`TguiControls.cs`, `HtmlView.cs`) for text that bypasses
`Control.Text`.

### 4.6 Fonts

Every pixel font gets a Cyrillic fallback (Godot's `Font.fallbacks`), so Latin text keeps tg's look and Russian is
drawn in a matching pixel font. First choice: BandaStation's Russian versions of the same fonts, if their licences
allow. Pixellari and VCR OSD Mono have no Russian version there: pick an open pixel font with Cyrillic of the same
height. Check line heights and widths against `MaptextLayout`, since runechat and balloons are measured in pixels.

### 4.7 The language option

Settings gets "Language" (English, Русский), stored in `PlayOptions` as a language code, applied at once without a
restart where possible. The first start picks the system language when a translation for it exists. The lobby and
the connect screen are translated too, so the option is read before they are built.

### 4.8 Input in Russian

- Say-mode and radio keys typed on the Russian layout (BandaStation's `saymode.dm` maps them): the same key in
  either layout selects the same channel.
- Emotes: `*крик` works as `*scream` (`ru_emotes.toml`, `translate_emotes.dm`).
- Console and dev commands stay English.

### 4.9 The guidebook

In Russian the guidebook shows BandaStation's wiki (D368), downloaded on the player's machine exactly as the English
one downloads tg's (`docs/ai/specs/guidebook.md`): only when the player asks, the list of guides first, then each
page when it is opened. Nothing of the wiki is in the repository or a build, since it declares no licence.

- The wiki's host, API address and page list become per language: `WikiClient.Host` (`wiki.tgstation13.org`) and
  `GuidebookWikiPages` today hold tg's alone. The network rule stays one host per language, HTTPS only.
- The Russian page list is chosen from that wiki's 377 articles by the rules that chose tg's 324 (no pages about the
  server, its rules, its community or tg's 2D interface).
- BandaStation's wiki runs MediaWiki 1.43; tg's converter was written against tg's wiki. Check its templates, tables
  and image handling on the Russian pages, and the contents groups, which come from the wiki's categories.
- Downloaded pages are kept per language, so switching the language does not delete the other set.
- Every page names its wiki page, its address and its source at its foot, as tg's pages do. The licence line says
  that the wiki states none.
- Its pages describe BandaStation, which differs from tg in places (its own jobs, antagonists and balance). The
  guidebook's panel says whose wiki it is.

Telling SS220 is a courtesy and lowers the risk of them blocking the game's requests (open question 3).

The guidebook's own generated pages (controls, maps, settings) are interface text and come with `ui.po`.

### 4.10 Not in scope

- Text painted into sprites and models (signs, posters, labels on machines).
- Admin and log text, console commands, the map editor (it stays English unless asked).
- Translating what players write.

## 5. Getting the Russian text

### 5.1 Import from BandaStation (human quality)

A tool, run by a developer, not at build time. BandaStation is cloned next to the repository
(`../BandaStation/`, read-only, not part of the repository, like `../tgstation/`); its history contains upstream tg,
so the merge base is available locally.

1. **Names.** Copy `translations/public/ru_names/*.toml` into `names.toml` (one file). Report which of our 23,839
   names have an entry.
2. **Messages.** For each file BandaStation changed under `code/`, compare it at the merge base and at
   BandaStation's head. Pair the string literals of removed and added lines of each change, in order, when their
   counts match; skip and report the rest for manual pairing.
3. **Convert a pair to a template.** The English literal becomes the key by the rule of `translation-rules.md` 5.2
   (each embedded expression becomes `[]`). The Russian literal's embedded expressions are matched to the English
   ones by their source text after removing the grammar helper around them; each becomes `[n]` with the form the
   helper asked for (4.3). A Russian literal with an expression that matches nothing is reported, not guessed.
4. **Keep only keys we have.** A pair enters `messages.po` or `descriptions.po` when its English key exists in our
   code (our snapshot is `1d99bd7f`, 2026-10-04; BandaStation's base is five weeks newer, so most keys match). The
   rest is kept in a side file: it becomes useful as the port moves to newer tg.
5. **tgui and strings.** tgui windows: pair JSX text and string props the same way, against our C# windows' strings.
   `strings/`: take the files BandaStation translated, key by key for JSON, line by line for text files.
6. Every imported entry is marked with its source (a PO comment), so reviewers know it is human text.

### 5.2 The rest (draft, then review)

- **Draft.** Every key without a translation gets a machine draft, marked fuzzy in the PO file (the standard
  "needs review" flag). The draft is made with the glossary: `names.toml` for names, and a term list built from the
  imported pairs and SS1984 Paradise's wording for jobs, departments, chemicals and tools. Game messages with
  arguments are drafted in the syntax of 4.3. No paid service is connected for this (D61, D85): the drafts are
  written in the working sessions, in batches by domain.
- **Names first.** A missing name needs six cases and a gender; draft them all, since every message that mentions
  the object depends on them.
- **Review.** Fuzzy entries are reviewed by people who play. A hosted translation site (Weblate hosts open-source
  projects for free) lets the community do this without git; it reads and writes the same PO files.
- **Order of review by what players see most**: the level 2 dev counter (4.4) and a played round give the frequency
  of each key; review goes down that list.
- **Checks in the tool, run in the tests**: every `[n]` in a translation exists in the key; forms are valid; HTML
  tags are balanced and the same as the key's; no Latin lookalike letters inside Russian words.

Quality is tracked per domain as the share of entries that are human-written or reviewed. A language is offered in
Settings from the start, labelled as incomplete until that share is high (open question 2).

## 6. Stages

Each stage ends in a working game and a commit. The build stays clean and the touched tests pass, as always.

| # | Stage | Result | Rough size |
|---|---|---|---|
| 1 | Locale core | The PO and `names.toml` loaders, the template renderer with the forms of 4.3, the grammar rules for number forms, unit tests with Russian examples; shared by client and tools | 3-4 days |
| 2 | Extraction tool | `tools/Anomaly.Tools.Locale`: scans `I18n.T` calls, type defaults, the client's strings and the tgui windows; writes the `.pot` files; the drift test | 3-4 days |
| 3 | The interface | The Language option, `TranslationServer`, `ui.po` loaded, strings built in code go through `Tr`, the label comparisons keep their English keys; the lobby and menus switch language | 5-7 days |
| 4 | Fonts | Cyrillic fallbacks for the five pixel fonts, layout checked for runechat, balloons, tooltips | 1-2 days |
| 5 | Level 1 lookups | Names, descriptions and argument-free messages translated where they are drawn: chat, balloons, tooltips, examine, radial, hints, inventory, tgui data | 4-6 days |
| 6 | BandaStation import | The import tool of 5.1; `names.toml`, `messages.po`, `descriptions.po`, `strings/` filled; a coverage report; `CREDITS.md` | 5-7 days |
| 7 | Measure | A played round with the counters: the share covered, the lines that lose their record, the most frequent untranslated keys | 1-2 days |
| 8 | Level 2 delivery | The records in `I18n.T` and the wrappers, the protocol change, the client rendering Russian templates with cases and gender; a gameplay test with a Russian client and an English client in one round | 8-12 days |
| 9 | Russian input | Say-mode keys on the Russian layout, Russian emote names | 1-2 days |
| 10 | Drafts | Machine drafts for every missing key, with the glossary and the checks of 5.2 | 5-8 days of sessions |
| 11 | Guidebook | The Russian guidebook from BandaStation's wiki (4.9): per-language host and page list, the converter checked on its pages | 3-5 days |
| 12 | Review | Community review, most-seen text first; ongoing | months |

Stages 1 to 6 give a game whose interface, names, descriptions and simple messages are Russian, with BandaStation's
text. Stage 8 adds the messages with arguments. Stages 1 to 11 are about 6 to 8 weeks of work; stage 12 is what
turns draft quality into full quality.

Each stage that changes what a player sees adds a line to `CHANGELOG.md`. Stage 8 changes the protocol version.
Gameplay tests: a Russian client sees a translated balloon, chat line, examine and window; an English client in the
same round sees English.

## 7. Risks

- **Records lost to concatenation.** Messages built with `+` or from lists arrive without a template. Stage 7
  measures how many; the fix is marking the hot ones, one by one.
- **Grammar of composed text.** tg composes sentences from pieces written for English word order (`english_list`,
  examine lines assembled from fragments). Some need their own Russian assembly; `presentation-seam.md` already
  lists joined lists as open.
- **Names that change at run time** (labelled, renamed, "broken X"): only the templates give them a case; a bare
  renamed name stays as typed.
- **BandaStation drift.** Its text follows a newer tg than our snapshot; unmatched keys wait in the side file.
- **Long Russian text** in fixed-width interface elements: Russian runs about 15-25% longer than English.
- **Review capacity.** Full quality depends on people reviewing about 85,000 strings.

## 8. Open questions for the owner

1. **Delivery (4.4).** D75 says the client localizes; this plan follows it. Confirm the two levels and the
   single protocol change in stage 8.
2. **When Russian is offered.** From the first stage, labelled incomplete (the plan's default), or only when a set
   share is reviewed.
3. **Contact SS220.** Tell them we use BandaStation's translation (the licence allows it without asking) and that
   the game's Russian guidebook downloads their wiki on players' machines (D368); confirm the name files and fonts.
   Contributing our fixes back is possible, since the text is theirs in form.
4. **Review site.** Hosted Weblate for community review, or pull requests only.

## 9. What was not checked

- The licences of BandaStation's Russian font files.
- How much of BandaStation's tgui is translated.
- How many of our keys the import will match: the 60% figure is a sample of 17 files, the random sample gave 36%.
- BandaStation's whole tree was not downloaded; all numbers about it come from samples through the GitHub API.
- BlueMoon's licence.

## 10. Sources

- BandaStation: https://github.com/ss220club/BandaStation ; its wiki: https://bs.ss220.club
- SS1984 Paradise: https://github.com/ss220-space/Paradise
- Fluffy Frontier: https://github.com/Fluffy-Frontier/FluffySTG
- BlueMoon: https://github.com/BlueMoon-Labs/MOLOT-BlueMoon-Station
- TauCeti: https://github.com/TauCetiStation/TauCetiClassic
- BYOND hub server list: http://www.byond.com/games/exadv1/spacestation13
