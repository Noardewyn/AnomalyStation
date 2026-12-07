# Unnamed clicks, batch 1: Alt-click names

**Status: approved 2026-12-06, written in `src/Core/Tg/Infrastructure/HintNames.AltClicks.cs`.** The code has the final names. These
differ from the draft below: taking a thing out is "Remove" everywhere (Remove disk, Remove ID, Remove sample); the rice hat is "Lower" /
"Raise" (tg's "You lower the hat"); the space suit's Alt click opens and shuts its cell cover ("Open cell cover" / "Close cell cover",
`toggle_spacesuit_cell`); the pipe cleaner is "Pull up"; the bronze chair is "Spin" / "Stop spinning"; the training toolbox is "Press Lap".
A golf cart's rider removes the key, and anyone else opens or shuts the hood.

The 88 Alt-click handlers that `docs/ai/research/unnamed-clicks.md` lists as unnamed, each with a draft name read from its tg proc.
Approved rows become `HintNames` rows (DV764). The rules used:

- A name is a short verb phrase in the words of tg's feedback text, its item action or its examine hint ("Flip", "Remove tank").
- A toggle is named by what the click does now: "Open / Close" means "Open" while closed, "Close" while open.
- **Shown when** is the state check of the row. Outside it the click gets no name.
- **hide** means the click does nothing or only refuses (`HintNames.DoesNothing`), so the wheel and the bottom hint drop it. In every
  other state it stays "Use" until it gets a name.
- `?` marks a row whose state check needs a closer look in tg's code before it is written.

| # | Type (tg handler) | Live | Draft name | Shown when | Otherwise |
|---|---|---|---|---|---|
| 1 | `/obj/item/grenade/barrier` | 1 | Change mode | always | |
| 2 | `/obj/machinery/computer/dna_console` | 1 | Eject disk | a disk inside | hide |
| 3 | `/obj/machinery/computer/piratepad_control/civilian` | 1 | Eject ID | an ID inside | hide |
| 4 | `/obj/machinery/computer/prisoner` | 3 | Eject ID | an ID inside | hide |
| 5 | `/obj/machinery/defibrillator_mount` | 10 | Remove defibrillator | a defib mounted, clamps open, a free hand | hide |
| 6 | `/obj/machinery/dna_infuser` | 1 | Eject sample | a sample inside, not running | hide |
| 7 | `/obj/machinery/harvester` | 1 | Rotate output / Start harvesting | panel open / closed and can harvest | hide |
| 8 | `/obj/machinery/sleeper` | 8 | Close / Open | open / closed | |
| 9 | `/obj/machinery/space_heater/improvised_chem_heater` | 1 | Remove beaker | a beaker inside | hide |
| 10 | `/obj/machinery/stasis` | 2 | Turn on / Turn off | off / on, toggle cooldown over | hide |
| 11 | `/obj/item/airlock_painter` | 3 | Remove ink | an ink cartridge inside | hide |
| 12 | `/obj/item/airlock_painter/decal/cyborg` | 1 | | never | hide |
| 13 | `/obj/item/analyzer` | 3 | Check barometer | not cooling down | hide |
| 14 | `/obj/item/borg/apparatus` | 9 | Drop item | holding an item, the user is a silicon | hide |
| 15 | `/obj/item/borg/apparatus/organ_storage` | 1 | Drop organ | holding an organ | hide |
| 16 | `/obj/item/borg/cleaner_box` | 1 | Lock / Unlock | unlocked / locked | |
| 17 | `/obj/item/broadcast_camera` | 4 | Microphone off / Microphone on | on / off | |
| 18 | `/obj/item/construction/plumbing` | 2 | Open menu | always | |
| 19 | `/obj/item/desynchronizer` | 1 | Set duration | always | |
| 20 | `/obj/item/flamethrower` | 3 | Remove tank | a tank inside | hide |
| 21 | `/obj/item/geiger_counter` | 1 | Reset count | switched on | hide |
| 22 | `/obj/item/healthanalyzer` | 5 | Show limb damage / Hide limb damage | the scanner has modes | hide |
| 23 | `/obj/item/implantpad` | 1 | Remove case | a case inside | hide |
| 24 | `/obj/item/lipstick` | 10 | Change style | always | |
| 25 | `/obj/item/pillow` | 5 | Remove tag | tagged | hide |
| 26 | `/obj/item/plunger` | 2 | Set layer | always | |
| 27 | `/obj/item/quantum_keycard` | 1 | Unlink | linked to a pad | hide |
| 28 | `/obj/item/radio/headset` | 46 | Loud mode on / Loud mode off | a command headset | hide |
| 29 | `/obj/item/reagent_containers/borghypo` | 11 | Set amount | always | |
| 30 | `/obj/item/rwd` | 3 | Change cable layer | always | |
| 31 | `/obj/item/spear/explosive` | 1 | Set war cry | always | |
| 32 | `/obj/item/stack/medical/mesh` | 2 | | never (closed: refusal; open: nothing) | hide |
| 33 | `/obj/item/stack/wrapping_paper` | 3 | Change colors | always | |
| 34 | `/obj/item/storage/belt/sheath` | 13 | Draw | not empty | hide |
| 35 | `/obj/item/storage/bubblegum_wrapper` | 1 | Take gum | not empty | hide |
| 36 | `/obj/item/storage/lockbox/medal` | 8 | Open lid / Close lid | unlocked, closed / open | hide |
| 37 | `/obj/item/swapper` | 1 | Unlink | linked ? | hide |
| 38 | `/obj/item/tank/internals` | 26 | Toggle internals | always ? (tg's action: "Set Internals") | |
| 39 | `/obj/item/taperecorder` | 2 | Play | always ? | |
| 40 | `/obj/item/training_toolbox` | 1 | Lap counter | always | |
| 41 | `/obj/structure/chair/bronze` | 1 | Spin | always | |
| 42 | `/obj/structure/closet/crate/secure/loot` | 1 | Enter code / Open / Close | locked / unlocked closed / open | |
| 43 | `/obj/structure/etherealball` | 1 | Lock / Unlock | unanchored / anchored | |
| 44 | `/obj/structure/sacrificealtar` | 1 | Sacrifice | a mob buckled | hide |
| 45 | `/obj/structure/training_machine` | 1 | Unbuckle / Remove item | a mob buckled / an item attached | hide |
| 46 | `/obj/structure/sign/painting` | 7 | Change frame | a canvas whose frame can change | hide |
| 47 | `/obj/machinery/atmospherics/components/unary` | 79 | Crawl in | the user can ventcrawl | hide |
| 48 | `/obj/machinery/portable_atmospherics` | 32 | Remove tank | a tank inside | hide |
| 49 | `/obj/machinery/portable_atmospherics/pipe_scrubber` | 1 | | never | hide |
| 50 | `/obj/item/toy/cards/deck` | 10 | Shuffle | held in both hands | hide |
| 51 | `/obj/item/supplypod_beacon` | 1 | Unlink | linked to a console | hide |
| 52 | `/obj/item/clothing/glasses/debug` | 1 | X-ray on / X-ray off | off / on | |
| 53 | `/obj/item/clothing/glasses/eyepatch` | 4 | Flip | always | |
| 54 | `/obj/item/clothing/head/costume/rice_hat` | 1 | Reverse | always | |
| 55 | `/obj/item/clothing/head/fedora/inspector_hat` | 1 | Set prefix | always | |
| 56 | `/obj/item/clothing/head/helmet/sec` | 1 | Flip visor | always | |
| 57 | `/obj/item/clothing/head/helmet/space` | 26 | Adjust visor | always ? (tg's action of the same name) | |
| 58 | `/obj/item/clothing/head/soft` | 16 | Flip | always | |
| 59 | `/obj/item/clothing/mask/animal` | 26 | Voicebox off / Voicebox on | the voicebox can toggle, on / off | hide |
| 60 | `/obj/item/clothing/mask/bandana` | 20 | Tie on neck / Untie | a mask / a neckerchief, held, not worn | hide ? |
| 61 | `/obj/item/clothing/mask/breath` | 3 | Adjust | always ? (tg's action: "Adjust Item") | |
| 62 | `/obj/item/clothing/mask/facescarf` | 2 | Adjust | always ? | |
| 63 | `/obj/item/clothing/suit/hooded/wintercoat` | 26 | Zip / Unzip | zippable, open / zipped | hide |
| 64 | `/obj/item/clothing/suit/space` | 28 | Thermal regulator on / off | ? (tg's action: "Toggle Suit Thermal Regulator") | |
| 65 | `/obj/item/detective_scanner` | 1 | Clear logs | always | |
| 66 | `/obj/machinery/icecream_vat` | 2 | Remove beaker | a beaker inside | hide |
| 67 | `/obj/machinery/biogenerator` | 1 | Eject beaker | a beaker inside | hide |
| 68 | `/obj/item/clothing/suit/hooded/cloak/goliath` | 1 | Adjust | held, not worn | hide |
| 69 | `/obj/item/stack/marker_beacon` | 3 | Select color | always | |
| 70 | `/obj/machinery/mineral/ore_redemption` | 2 | Rotate input and output | ? (panel open in tg's examine?) | |
| 71 | `/obj/structure/marker_beacon` | 13 | Select color | always | |
| 72 | `/mob/living/basic/bot` | 31 | Lock / Unlock | ? an ID with access in hand | hide |
| 73 | `/obj/item/brain_processor/positronic` | 3 | Set personality | always | |
| 74 | `/obj/machinery/modular_computer` | 17 | Eject ID | ? an ID in the computer | hide |
| 75 | `/obj/item/paper` | 357 | Fold plane | always | |
| 76 | `/obj/item/paper/carbon` | 1 | | never (no copy: refusal; copied: nothing) | hide |
| 77 | `/obj/item/papercutter` | 1 | Take paper / Take blade | paper inside / a loose blade | hide |
| 78 | `/obj/structure/pipe_cleaner` | 9 | Cut | always ? | |
| 79 | `/obj/item/gun/ballistic/automatic/l6_saw` | 5 | Open cover / Close cover | closed / open | |
| 80 | `/obj/item/gun/ballistic/bow` | 5 | Take arrow | an arrow nocked | hide |
| 81 | `/obj/item/reagent_containers/chem_pack` | 1 | Seal | not sealed | hide |
| 82 | `/obj/item/sales_tagger` | 1 | Set profit cut | always | |
| 83 | `/obj/machinery/computer/emergency_shuttle` | 1 | Hijack | the user can hijack (an antagonist only) | hide |
| 84 | `/obj/machinery/transport/crossing_signal` | 5 | Rotate | ? | |
| 85 | `/obj/vehicle/ridden` | 27 | Remove key | a key in, the user riding | hide |
| 86 | `/obj/vehicle/ridden/golfcart` | 3 | Open hood / Close hood | ? the user seated | hide |
| 87 | `/obj/vehicle/ridden/lavaboat/dragon` | 1 | Bottle | always ? | |
| 88 | `/obj/machinery/mailsorter` | 1 | Rotate output | ? | |

## Answered questions

All three: yes. Hijack is named only for a hijacker, Crawl in only for a mob that can ventcrawl, and one word, "Remove", is used throughout.


- Row 83 (Hijack): naming it only for a hijacker shows other players nothing. Showing it to a hijacker on the shuttle console is fine?
- Row 47 (Crawl in): 79 vent and scrubber types; named only for a mob that can ventcrawl, hidden for everyone else.
- Rows 2-4, 74 use "Eject"; rows 9, 20, 48, 66 use "Remove", following tg's feedback text. Use one word for all?
