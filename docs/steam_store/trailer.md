# Trailer

A first cut exists, 1 minute 2 seconds, 1920 x 1080, 60 frames a second, all of it recorded from the real game. No drawn film parts, no voice.
Rules: [steam_facts.md](steam_facts.md).

**The direction (from the owner):** dark and heavy, like the title song. **The idea in one sentence:** one small fire in a dark forest, work that
never stops, and something huge that you face alone or with three friends.

- It opens in the dark: one fire, one player, one soft deep hit. Then three deep hits, each with a monster, and silence between them.
- The fire is the only warm thing. Calm work is short, dark and close.
- Few, heavy words, gold on dark, four at most. No jokes, no pets.
- One soft breath near the end, the four at the fire, then the last hit and the name.
- Honest: only real pictures of the game. The cut makes them a little darker at the edges; nothing is added except the words. The three
  friends are pretend players, and the raid was really fought to the end by the game's own rules.

## Shot by shot (the main cut, to the title song)

| Time | What is seen | Words on screen | Shot file |
|---|---|---|---|
| 0:00 | Black, then the fire with one player. Only the fire is heard. | One fire. | r01_alone |
| 0:04 | Deep hit: the Clock King. Black. Hit: Hroth in the ice. Black. Hit: Nightmaw. Black. | none | r02, r03, r16 |
| 0:08 | The two soft bars of the song: elderwood at night, then starmetal in the mine | Your work never stops. | r05_work |
| 0:11 | The song drops: a starmetal sword at the forge, then fishing at the Starfall Lagoon | none | r05_work |
| 0:15 | "Welcome back" after 9 hours away | Even while you sleep. | r09_back |
| 0:19 | The golden flash of a legendary find, the Cloak of the Night King | none | r10_legend |
| 0:22 | Knight against Hroth, knight against the Clock King, archer against the Void Stalker, mage against the Starfall Tyrant until his hammer lands | Face the dark. | r03, r02, r11, r12 |
| 0:31 | The ruins of the town around one fire; all ten buildings rise | Rebuild what fell. | r14_town |
| 0:36 | The party page: one after the other is ready | Alone, or four together. | r16_raid |
| 0:39 | The raid on Nightmaw, cuts get shorter | none | r16_raid |
| 0:48 | The music stops. Four at the fire, only crackling. | Keep the fire burning. | r19_four |
| 0:52 | Nearly silent. The last hit lands with the deep hit: "Nightmaw is beaten". | none | r16_raid |
| 0:56 | Black, the last deep hit, the fire and the name | An idle RPG for one to four players | r18_logo |

No release date and no "wishlist now" in the video, so it can stay up for years. Steam has its own button next to it.

## Sound

- **Main cut: the title song** ("Pachari", 140 beats a minute). All cuts are counted in its beats. Its soft first bars lie under the work, its drop on
  the forge, and the soft bars come back under the name.
- **Second cut to compare: Oathbreaker** (138 beats a minute, darker and slower to build). Same pictures, same plan, other beat.
- The deep hit is made from the first beat of our title song, a boss sound and the falling sound, one octave down, with a few echoes. Nothing from outside, and no noise.
- Only the music and the deep hits are heard. The clips' own sounds (axe, pickaxe, anvil, hits) are switched off: they were recorded with
  background loops of noise under them, which the owner did not like. `set own 1` in a plan brings them back once the clips are recorded again.
- Loudness about -14.5 LUFS, highest point about -1.4 dB. The owner listened to the first version (20 December 2026) and found it noisy; this
  version without the noise has only been measured. The owner should listen again.

## Taking every shot again

Everything lies in [film/](film/). It only works in a test copy of the project, never in the real one:

1. Copy `Film.cs`, `Film.Cast.cs`, `Film.Mates.cs` to `Assets/Pachari/Editor/Playtest/` and `FilmTime.cs` to `Assets/Pachari/Scripts/` of the copy.
   Do not commit them there. `Film.Cast.cs` writes into the saves of that copy, so the copy needs its own product name.
2. Put the folder with the scripts next to the copy and set the folder at the top of `film.sh` and `look.sh`. `u.sh` starts and stops Unity.
3. Start Unity, start Play Mode, then:
   - `film.sh r05_work` records one shot again, `film.sh all` all of them, `store.sh` the nine store pictures.
   - `cut.sh title` or `cut.sh oathbreaker` cuts the trailer. The plan is in `cut/title.txt`, in beats: which clip, from which second, how long, which words.
   - `check.sh <video>` makes sheets with a picture every half second, `look.sh <clip>` the same for one clip. Look at them every time.

Good to know:

- Fights are never the same twice. After recording `r16_raid` again, look at `r16_a`, `r16_b` and `r16_c` and choose the seconds in `cut/*.txt` anew. The moment
  Nightmaw falls is found by itself (`win-4`).
- Raids are only open on Saturday and Sunday. On other days use `mates test` in the shot, and keep the words it brings out of the picture.
- `film.sh` reports words that must not be seen (TEMP, test player, Debug). The reactions above the players are still plain words; leave them out.
- The videos are not in git. They lie in the folder of the scripts.

## Before the upload

- The owner watches and listens, and picks one of the two cuts.
- Record again what has changed in the game since December 20, 2026: grown pets, treasure maps and the rest of the late game came later.
- Steam takes MP4, H.264, 5,000 Kbps or more; ours has about 20,000.

## Two short versions (not made yet)

- **15 seconds** for posts: the fire, the three hits, the mage, the raid, the last hit, the name.
- **6 seconds, looping, no sound** for the store text: `r19_four` at the fire.
