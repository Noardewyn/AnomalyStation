# The dwarf (GitHub issue #25)

A playable species of the port's own, not in tg. Requested in GitHub issue #25 ("Adding Dwarf race"); the owner replied "Looks good
to me". Built on tg snapshot `1d99bd7f`'s mechanics as far as they go (D86), with its visuals and sounds (D142), drawn under D338 (the
human body with tg's sprites). Its code is the port's own classes registered by `[assembly: DmPortType]`, as DV584's weapon pad.

## 0. Decisions

All settled by the contributor on 2026-12-05, after the owner approved the issue.

- **Q1. The alcohol numbers use tg's drunkenness.** No separate BloodEthanol pool. A dwarf gets drunk by tg's ethanol
  (`alcohol_reagents.dm:51-81`) and its tiers are bands of tg's `drunk_value` (`/datum/status_effect/inebriated`), the bands of tg's
  Drunken Resilience quirk (`drunk_healing.dm`: 6-40, 41-60, 61+). Drinks keep tg's `boozepwr` (ale 65). Mapping in 2.2.
- **Q2. The Personal Grudge is an NtOS (PDA) program**, not an action.
- **Q3. No new art.** The body is the human's at tg's `TRAIT_DWARF` height (0.83 of the human picture, close to the issue's 0.82) and an
  appearance `transform` 1.08 wide. Drinks, flask and eyes reuse tg's sprites; emotes reuse tg's sounds.
- **Q4. No owner decision to record.** The owner approved the issue. The species is one deviation row in `DEVIATIONS.md` citing issue
  #25 (draft in section 6); its code sites carry `// DEVIATION(DVn)`.
- **Q5. Tables.** Both tg traits: `TRAIT_DWARF` (walks through tables and flipped tables, `TRAIT_PASSTABLE`) and `TRAIT_STUBBY_BODY`
  (1.5x on every other climbable, `climbable.dm:87`). Until D6 the 3D capsule still stops at tables, so a dwarf climbs them at 1.5x.
- **Q6. Pacing.** The dwarven liver slows tg's drunk decay (`drunk.dm:69`, 4% + 0.01 every 2 s) to a quarter (1% + 0.0025), the one
  tuning knob, set by a core test that drinks one 50 u ale from sober and measures the minutes per tier (target about 15 minutes of
  Tier 1 or higher per mug). At a quarter of the decay one mug of tg's ale (boozepwr 65) peaked near 98 and touched the coma, so the
  contributor added a second knob on 2026-12-06: a stout liver gets 0.62 of the drunkenness tg's ethanol adds (`STOUT_DRUNK_GAIN`),
  which the same test tunes so the mug peaks below 91, around 85 (measured 85.9, 15.9 minutes of Tier 1 or higher); three mugs back
  to back still reach the coma. Stronger drinks (whiskey 75, absinthe 80, stone cold stout 100) then peaked past 91, so a third rule
  followed: a drink stronger than ale counts as ale (65) for the gain, and its strength shows as an afterglow once it has left the
  blood and stomach, and no other drink is left either: the decay halved for 20 s per point of the strongest boozepwr above 65 (in
  full from 15 u of strong drink, shorter for less). Every single 50 u serving now peaks near
  86, and the Tier 1+ minutes grow with strength (ale 15.9, whiskey 17.5, absinthe 18.4, moonshine 20.9, stout 21.7). After any coma,
  no new one for 3 minutes, and one Bacchus' Blessing dose brings at most one coma.
- **Q7. tg's drunk side effects.** A dwarven liver suppresses all of them except slurring (dizziness, confusion, vomiting, blur, toxin,
  `drunk.dm:186-222`). The drunk gun spread becomes a flat 8 degrees at Tier 3 and 0 below. The Ancestral Coma replaces the 91+ blackout.
- **Q8. Heat threshold** 373.15 K (the issue's number; it is +33 K over the human's 340.15 K, not +60 K).
- **Q9. Sober stamina** 1.12x as written (a mob has 120 stamina and a disabler does 30, so it is still 4 shots).
- **Q10. Shock.** The species' `siemens_coeff` is 1.38, tuned so a shock nets 1.35x a human's through the real path: tg's `take_overall_damage` (`carbon/damage_procs.dm`) hands each limb's physiology cut on to the next limb, so spread burn lands at about 0.979 of its amount (1.5 measured 1.465x). Spread brute and burn mostly bypass the 0.9; damage to one limb gets it in full. The loop stays as tg has it. Only `electrocute_act` scales (shocked
  doors and grilles, cables, tesla and supermatter zaps); stun batons and emitter beams keep their own numbers.
- **Q11. Tool speed** applies to tg's `use_tool` only (welders, wrenches, crowbars, pickaxes, drills), never every `do_after` and never
  weapon clicks.
- **Q12. Zero-G push 0.6x** is a movespeed modifier that applies only while floating (`movetypes = FLOATING`); tg's drift is unchanged.
- **Q13. Rock-Sense** is species eyes with tg's low lighting cutoff (`LIGHTING_CUTOFF_REAL_LOW`) and a warm `color_cutoffs` tint
  everywhere; the ash-storm clause is dropped (tg's ash storm has no eye sting).
- **Q14. Beard.** It singes after 5 continuous seconds on fire with 3+ fire stacks (`COMSIG_FIRE_STACKS_UPDATED`); resisting (stop, drop
  and roll) resets the count. "Masked" is any worn item that hides facial hair (`HIDEFACIALHAIR`). Regrown when a beard is set again by
  tg's means (barber's aid, a mirror) or after 15 minutes (a timer of the port's own).
- **Q15. Grudge flow.** The server notes each slight (more than 25 damage dealt by one person within 10 s; one's ID card or pickaxe taken
  from one's body; one's beard shaved by another); the app lists them and the dwarf presses "Write in the book" to make an entry. At most
  5 entries; one moodlet of -2 per entry (at most -10).
- **Q16. Roundstart.** In the default Character Setup list (a port list beside `TgRoundstartRaces`), with the human's
  `changesource_flags`.
- **Q17. First-person eye.** A human picture shorter than a normal human's scales the first-person eye (D157) by the ratio (about 1.08 m
  for a dwarf); client only, also right for tg's dwarfism mutation.
- **Q18. Small cuts.** No warm Tier 2 vignette (tg's drunk alert and blush already show it); "sob" is tg's `cry` emote; "Cellular/Clone
  1.00x" is dropped (tg has no clone damage at the snapshot); the flask is tg's plain `flask` (60 u) holding 30 u of ale, named "pewter
  flask".

## 1. Scope

- Species `/datum/species/dwarf`: name "Dwarf", plural "Dwarves", id `dwarf`; the human's limbs, hair, skin tones, language and blood.
  Code ids say `dwarf` or `stout`; never Games Workshop names (Dawi, Bugman, Karaz, Dammaz Kron). Lore text is original (the issue's
  "Ferric Belt delvers").
- The stat block, the Liquid Courage metabolism, Iron Gut, two drinks, the beard rule, the Grudge app, Rock-Sense, Ore Eye, the pocket
  flask, the counterplay.
- Out: tg quirks stay unported (D332, D339); the dwarf uses the traits some quirks grant (`TRAIT_STUBBY_BODY`, `TRAIT_STRONG_STOMACH`),
  not the quirk datums. No 3D model (D338); `required-models.md` "Species parts" gets: "Dwarf: the human body at tg's dwarf height, 1.08
  wide; no own art".

## 2. Mapping

R = reuse tg or the port as is; H = a small hook in translated tg code (`DEVIATION`); N = new code of the port's own.

### 2.1 Body and stat block (D1)

| Issue | How |
|---|---|
| Scale 0.82 Y | R `TRAIT_DWARF` in `inherent_traits`: tg's dwarf height and "Gnome" displacement filters (`human_update_icons.dm:860-880`); the client draws displacement |
| Dwarfism on a dwarf | N the port's own (tg has no stacking): a dwarf who also has tg's dwarfism (`TRAIT_DWARF` from his species and from the mutation) gets a height of the port's own, `HUMAN_HEIGHT_DWARF_DWARFISM` (5): the Gnome cut once more (sizes 4 and 6, 10 of the human's 29 rows; offsets -10 and -8), in the world and the preview; losing either source steps back (the dwarf height, or tg's dwarfism height on the new species); a human with dwarfism keeps tg's dwarf height; the first-person eye drops to 19/29 |
| Scale 1.08 X | N `on_species_gain` multiplies `transform` by `Scale(1.08, 1)`, `on_species_loss` divides; the client applies an appearance's affine |
| Walk under flipped tables | R `TRAIT_DWARF` gives `TRAIT_PASSTABLE` (`tables_racks.dm:236`); capsule: D6 |
| Table climb 1.5x | R `TRAIT_STUBBY_BODY` (`climbable.dm:87`) |
| Walk 0.90x | N `/datum/movespeed_modifier/dwarf`, `multiplicative_slowdown` 0.17 (pattern: tg's settler modifier) |
| Zero-G 0.6x | N a second modifier with `movetypes = FLOATING` (Q12) |
| Knockdown and slip 0.75x | R `MODIFY_PHYSIOLOGY(PHYS_COEFF_KNOCKDOWN, 0.75)` |
| Heat 373.15 K | R `bodytemp_heat_damage_limit` (Q8) |
| Hunger 1.2x | R `MODIFY_PHYSIOLOGY(PHYS_COEFF_HUNGER_MOD, 1.2)` |
| Tool and mining 1.15x | H one factor in `use_tool`: `delay *= GET_PHYSIOLOGY(user, PHYS_COEFF_TOOL_SPEED)`, a physiology key of the port's own; the dwarf sets 1/1.15 (Q11) |
| Brute 0.90, Burn 0.90 | R `MODIFY_PHYSIOLOGY(BRUTE/BURN, 0.9)` at gain and the inverse at loss; physiology applies after armour (`_bodyparts.dm:720-746`), as the issue asks. tg's species `damage_modifier` is NOT used: it adds to armour |
| Shock 1.35 | R `siemens_coeff` 1.38 (Q10) |
| Toxin 0.50, Oxygen 1.35 | R `MODIFY_PHYSIOLOGY(TOX, 0.5)`, `(OXY, 1.35)` |
| Stamina 1.00 / 1.12 | R the `STAMINA` physiology, set by the dwarven liver's tier (D2): its Tier 0 multiplies it by 1.12 (sober), Tier 1 and up leave it at 1.00; the species itself has no stamina multiplier, so a human with a dwarven liver gets the 1.12 sober and a dwarf with a human liver has 1.00 |
| Subterranean Diet | R `TRAIT_STRONG_STOMACH`, and N a tongue subtype whose `disliked_foodtypes` leave out RAW and GROSS |
| Beards for all | R tg's facial hair preference; the random character and the preview get tg's "Beard (Dwarf)" (`facial_hair.dm:21`) |
| Character Setup | N description, lore and perks; the port's roundstart list (Q16) |
| Eye height | N client `BodyEyes` (Q17) |

### 2.2 Liquid Courage (D2)

The **dwarven liver** `/obj/item/organ/liver/dwarf` (`mutantliver`): 200 HP (2x), and a trait of the port's own on the organ,
`TRAIT_STOUT_LIVER`, that the drunk code reads. The tier logic is the liver's `on_life`, so a transplanted dwarven liver carries it.

| Issue | tg `drunk_value` | Tier |
|---|---|---|
| 0-10 | below 6 | 0 Stone-Sober |
| 11-35 | 6-40 | 1 Wetted Whistle |
| 36-70 | 41-60 | 2 Roaring Belly |
| 71-100 | 61-90 | 3 Brewer's Fury |
| 101+ | 91+ | Ancestral Coma |

- Spawn at drunk 20 (the issue's 28 u) at `post_equip_species_outfit`, with the pocket flask.
- Decay slowed for `TRAIT_STOUT_LIVER` (Q6); tg already keeps raising the drunk value while ethanol metabolizes, and for a stout liver ethanol adds 0.62 of tg's drunkenness (`STOUT_DRUNK_GAIN`, tuned with the decay so one 50 u ale from sober peaks near 86, in Tier 3 short of the coma, and gives about 16 minutes of Tier 1 or higher; three mugs back to back still reach the coma). A drink stronger than ale counts as ale (65) for the gain (`STOUT_GAIN_POWER`); its strength is an afterglow instead: the strongest boozepwr above 65 he has had (Bacchus' Blessing aside) counts, and once no drink with a positive boozepwr at all is left in his blood or stomach the decay is halved (`STOUT_AFTERGLOW_SLOWING`) for 20 s a point above 65 (`STOUT_AFTERGLOW_PER_POINT`), in full for 15 u or more of strong drink (`STOUT_AFTERGLOW_FULL_VOLUME`, the most seen at once) and proportionally shorter below, then the strength resets. A drink during the afterglow pauses it, and it resumes with what was left; only a drink stronger than ale in the pause can lengthen it, to the larger of the remainder and the length that drink alone gives (its own strength and the most of it seen at once), so a weaker drink never adds afterglow time and a drop adds only its own few seconds. It starts only after the drinking has finished (a weaker drink still in him, or tg's manly dorf at 50 in a dwarf's blood, keeps it waiting), so it never raises a peak.
- Tier 0: mood "dry throat" -3, tool speed x 1/0.9, stamina physiology 1.12 (the liver's, not the species'; from Tier 1 the liver takes it off again, so stamina is 1.00).
- Tiers 1-3: tg's drunk moodlet (+3 to +6) is kept as the mood. Heals per second out of combat (out of combat meaning outside the Belly Slosh pause below) on the liver's `on_life` at the issue's
  rates (0.10/0/0.25, 0.20/0.10/0.40, 0.35/0.15/0.60 brute/burn/stamina). "Belly Slosh": a brute or burn hit of 5+ pauses the brute and
  burn heal for 6 s.
- Tier 2: tool speed x 1/1.15; `stamina_regen_time` x 0.8 (tg has no gradual stamina regen).
- Tier 3: immune to the damage slowdown (soft crit's own stays); hunger x 2; the 8-degree spread (Q7).
- Ancestral Coma (91+, or Bacchus' Blessing): 20 s asleep (tg's sleep snores), heals 1.25/0.30/2.50 per second, drunk value lowered to 60 on waking (never raised: a coma ended by a full heal, a revival or a longer sleep leaves it as it is). Entered only when tg's sleep takes, so one immune to sleep stays drunk and decays. After any coma ends, however it ended, no new one for 3 minutes (`STOUT_COMA_COOLDOWN`; 91+ is then only Tier 3, with slurring and no blackout), and one Bacchus' Blessing dose brings at most one coma by its own trigger (any coma while it is in the blood spends it; the 91+ trigger is not limited by it). A dwarven liver put into a sleeper (a mid-coma transplant) brings no coma until the cooldown after he wakes.
- Drink It Off: at Tier 1+, venom, hunter spider venom, carpotoxin, histamine, mindbreaker and amanitin purge at 2x.
- Manly Dorf already heals a `TRAIT_DWARF` drinker (no change).

### 2.3 Culture (D3, D4)

- Beard singe (Q14) with `set_facial_hairstyle("Shaved")`; beard loss by any cause is noticed on the species' life tick.
- Dishonored Chin: mood -12, a grumble or cry emote every 2-4 minutes, `stamina_regen_time` x 1/0.85; held off while masked, cleared when
  regrown.
- Personal Grudge (Q2, Q15): NtOS program `/datum/computer_file/program/grudge`, installed on a dwarf's PDA; a tgui interface `NtosGrudge`
  in the client (pattern: the notepad). Settled when the target goes into crit or dies, is set to "Incarcerated" in the security records,
  or is knocked down by the dwarf: +8 mood for 10 minutes.
- Rock-Sense (Q13): species eyes.
- Ore Eye: on `COMSIG_MOB_MINED` with a hand pickaxe (not drills), 15% more ore (the fraction as a chance).

### 2.4 Counterplay and drinks (D5)

- Dwarf-Bane: antihol and haloperidol strip drunkenness by 15/s, deal 4/s forced stamina damage, jitter and slow, besides tg's effects.
- Stubborn Metabolism: medicines run at 0.75x (the tick's `metabolization_ratio`), removing the reagent as the golem and plasmaman livers
  do.
- Anvil Stout (2 ale, 1 iron, 1 nutriment): a dwarf gets +10 flat armour for 90 s; others get disgust.
- Forge-Fire Draught (Manly Dorf, capsaicin, welding fuel): a dwarf goes to drunk 61 (Tier 3); others take burn and toxin.

## 3. Packages

Each package: a `CHANGELOG.md` line, the DV row and its `DEVIATION` comments, a 0-warning build, filtered tests and `tools/test-quick.sh`,
a gameplay test, no AI attribution in commits (D93), one PR per package.

- **D1. The species and its stat block** (2.5 days, no protocol change): 2.1, the dwarven liver with only its 200 HP, Character Setup,
  the client eye, the `required-models.md` note.
- **D2. Liquid Courage** (3 days, no protocol change): 2.2.
- **D3. Beard and instincts** (2 days, no protocol change): the beard, Dishonored Chin, Rock-Sense, Ore Eye.
- **D4. The Grudge app** (2.5 days, no protocol change: a new tgui id over the existing tgui messages).
- **D5. Counterplay and drinks** (2.5 days, no protocol change): 2.4.
- **D6. The short body in 3D** (2 days, **protocol change**, the owner releases): capsules honour `TRAIT_PASSTABLE`; the server's
  limb-mask hit test applies tg's height offsets and the X scale. Also fixes tg's dwarfism mutation.

About 15 builder-days. Protocol: D6 only.

## 4. Tests

Core in `tests/Anomaly.Core.Tests/Gaps/DwarfD<n>Tests.cs`; gameplay in `tests/Anomaly.Server.Tests/Integration/DwarfD<n>GameplayTests.cs`
(pattern `SpeciesSP1GameplayTests`).

- **D1:** gain and loss leave every physiology key at 1; brute 10 after 50% armour is 4.5; shock nets 1.35x; knockdown 0.75x; toxin 0.5x;
  oxygen 1.35x; heat damage starts above 373.15 K; hunger 1.2x; a welder's delay x 1/1.15 and a non-tool `do_after` unchanged; the
  movespeed modifiers; the height and climb x 1.5; floor food makes no germs. Gameplay: Character Setup lists Dwarf; a dwarf joins;
  another client sees the height filters and the 1.08 transform; walk speed over 10 tiles.
- **D2:** one 50 u ale from sober, minutes per tier; each tier's heal, stamina, mood and tool factor; Belly Slosh; no dizziness, blur or
  toxin at drunk 80; spread 8 at Tier 3; the coma; venom purges 2x at Tier 1; a human with a dwarven liver gets the tiers and a dwarf
  with a human liver does not. Gameplay: a dwarf spawns at Tier 1 with the flask, drinks, heals; the coma reaches another client.
- **D3:** the singe, resisting, the razor, Dishonored Chin, masking, barber's aid, Ore Eye. Gameplay: a burning dwarf loses the beard.
- **D4:** slights noted, entries cost mood (cap 10), settling (+8, 10 min). Gameplay: open the app, write, settle.
- **D5:** antihol and haloperidol, medicines at 0.75x, both reactions and their effects. Gameplay: a medic injects antihol.
- **D6:** `MotionStep` passes a table with `PassTable`; a shot over the drawn head misses a dwarf; no misprediction (D314).

## 5. Risks

1. The X scale: code that sets `transform = matrix()` drops the 1.08; D1's test covers lying down and standing again.
2. Until D6 the server's limb masks hit a full-height human, and the capsule stops at tables (gaps tg's dwarfism already has).
3. Pacing: one decay knob may not fit both ale and spirits.
4. Physiology keys multiply with other sources; gain and loss must be exact inverses so a race swap leaves no residue.
5. Balance: Tier 3 heals stacking with Manly Dorf; the coma's heal.
6. The waiting model: the liver's `on_life` and the signal handlers follow `waiting-model.md` (emotes through `INVOKE_ASYNC`).
7. IP: lore and names stay generic; a review greps for Games Workshop names.

## 6. Deviation row (draft; number taken at merge)

| DVn | The dwarf, a playable species of the port's own (GitHub issue #25, approved by the owner on the issue): `/datum/species/dwarf`, the
dwarven liver and their port types (`[DmPortType]`); tg's hooks: a tool-speed physiology key read in `use_tool`; for a liver with
`TRAIT_STOUT_LIVER`, a slower drunk decay, no drunk side effects but slurring, a flat 8-degree Tier 3 spread and the Ancestral Coma in
place of the blackout | Not in tg; requested by a contributor and approved by the owner | `species_types/dwarf.cs`, `liver_dwarf.cs`,
`items.cs`, `drunk.cs`; Core `Gaps/DwarfD1Tests` |
