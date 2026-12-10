# Open notes: what to check by hand in the real client

Found by the shot reviews of group 1's packages and not fixed; each is small. The owner checks or fixes them; a computer that
fixes one removes its line.

- The fireman carry (LO26): the carried body draws slightly above the carrier's head; from the side the flat body reads as from the front; a clipped
  "Rew" label; the rider's head hides the carrier's name label.
- The sleeper (LO27): the HUD's "ANOMALY STATION / TEST ROOM" title overlaps the minimap box; the Sleeper window is ~90 px taller than its content.
- First-person pieces (LO28): the echoes fading after walking were not caught in a shot; riding-2 is much darker than riding-1; the raptor is barely seen
  under the hearts; the arrows are olive, not grey; riding-east's arrows overlap the asteroids. `outline.gdshader` (D298) has the same
  border-wrap sampling issue the echo shader had (dark, probably invisible).
- The library, MIDI and the poster (LO29): the MIDI instruments' loudness next to the piano and guitar, and the resampled top violin notes, need a real-client listen;
  a printed wanted poster needs a manual check (`spawn /obj/machinery/computer/records/security 3 6`, `give me
  /obj/item/card/id/advanced/gold/captains_spare`, log in, pick a record, print a missing poster and hang it: it shows the
  record's photo under the header); Meta server tests may shift seeds
  (random books no longer roll tg's prob(5) apology).
- The lipid extractor (LO30): running, its lamp reads olive under its own red light rather than green, and the smoke overlay
  was not seen in the shot; check both in the real client (spawn it, feed a man to 1000 nutrition, shut him in). It has no 3D
  model yet (required-models.md).
- Earlier: the disco floor draws one colour; the meateor eyeball is a flat disc; floor items drawn inconsistently; the WT-550's
  bayonet overlay on the floor; FPS with binoculars (2.5x reach); the open sleeper's model; a not-translated runtime in the curse of
  polymorph.
- The piggyback rider's own eye sits above the ceiling (LO26G): the owner fixes it.
