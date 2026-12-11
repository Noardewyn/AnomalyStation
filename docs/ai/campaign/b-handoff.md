# Computer B's work moves to computer A (2026-12-11)

Computer B is near its weekly limit, so computer A takes over computer B's items in section 1 of `parallel.md`: the rest of
group 2 and then group 4's antagonists. Computer B lands its last train (B6 and B8) and starts nothing new.

## Where it stands

- Plan: `docs/ai/specs/interface.md`. Done and on `campaign`: B1 to B6 and B8 (section 7 of the plan has each one's result).
- Left: B7 and B9 to B26, in the plan's order unless the owner says otherwise.
- Not checked in a running client yet: B1, B3, B4, B5, B6, B8. The owner checks them by hand; an agent adds scripted gameplay
  tests or a scripted client run (`--dev-after`, `--screenshot-after`) where a check is needed, never clicking through the client.
- The wire protocol is 109 while `Version.props` says 107 (warning ANOMVER01): a release waits for the owner.

## Numbers

Computer A keeps taking its own numbers for its own packages. For B's packages it takes them from computer B's range, starting at:

| Register | Next free in B's range |
|---|---|
| Decisions | D432 |
| Deviations | DV1340 |
| `not-translated.md` sections | 368 |
| Test seeds | 19160 |
| Package ids | B7, B9 ... (the plan's) |

## Notes from B's packages

- The light gate's `pre` mode runs only the core package tests: run the package's server filters by hand.
- B8 added font assets (`fa-regular-400.ttf`, `tgfont/*.svg`) that the icon converter copies into `godot/assets/tg`; rerun the
  converter on a computer whose copy predates it, or the outline and `tg-` icons keep their stand-in symbols.
- A localhost client is an admin only with the lobby on (`ENABLE_LOCALHOST_RANK`); with `--no-lobby` the admin tabs and verbs
  do not show.
