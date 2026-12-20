# Trailer plan

Length 55 seconds, 1920 x 1080, 60 frames a second, all of it recorded from the real game. No drawn film parts, no voice.
Rules: [steam_facts.md](steam_facts.md). The real clips are not recorded yet: that needs Unity.

**The idea in one sentence:** you sit at a fire with your friends, your work goes on, and together you beat something huge.

Steam people often watch without sound and leave within 10 seconds. So the game is on screen from the first frame, the first 10 seconds
already show camp, work and a fight, and the words on screen are few and large.

## Shot by shot

| # | Time | What is seen | Page and state of the game | Words on screen |
|---|---|---|---|---|
| 1 | 0:00 to 0:03 | The fire burns, four players around it, sparks go up. The picture slowly moves in. | Camp, four players, levels 40 to 75, side panels folded | none |
| 2 | 0:03 to 0:05 | Hard cut: a hit lands on a boss, big number, flash | Dungeon, Old Tock the Clock King, about 40 percent health | none |
| 3 | 0:05 to 0:09 | A click on a tree card. The bar runs, logs fly in. | Woodcutting, level 30 | Pick a job. |
| 4 | 0:09 to 0:13 | Four quick cuts of one second: rod, pickaxe, oven, anvil, each at the moment something is done | Fishing (level 45), Mining (50), Cooking (40), Smithing (55) | It keeps going. |
| 5 | 0:13 to 0:17 | The game closes. A dark second. The "Welcome back" window with finds and levels counting up. | Title screen, then welcome back after 9 hours away | Even when you are away. |
| 6 | 0:17 to 0:21 | Ore, bar, sword: three pages, the same item moves on | Mining, Smithing, then the gear window with the new sword | Everything you make is useful. |
| 7 | 0:21 to 0:24 | A legendary find: the golden flash, the piece large | A chest opened in the bank, level 70 | none |
| 8 | 0:24 to 0:33 | Fights: knight against Hroth in the ice, archer against the Frostveil Owl, mage against an Obsidian Golem; a special attack goes off in each | Frostbound Crypt, Spiritwood, Obsidian Citadel; one fighter each of level 65 to 80 | Knight. Archer. Mage. |
| 9 | 0:33 to 0:37 | A ruined building, a click, it stands new. Then the whole town. | Town, Blacksmith from level 0 to 1, then about half of the town done | Rebuild a town. |
| 10 | 0:37 to 0:41 | Friends: one asks for ore, one click gives it, a trade closes, a reaction above a head | Camp, request board and trade window | Help your friends. |
| 11 | 0:41 to 0:50 | The raid: everybody presses Ready, Nightmaw fills the picture, the weakness changes, styles change, the last hit, the reward | Party, then raid, four players of level 90, boss last at 5 percent | Raids every weekend. |
| 12 | 0:50 to 0:55 | Back at the fire, calm. The logo comes up. | Camp, as in shot 1, then the logo picture | Pachari |

No release date and no "wishlist now" in the video, so it can stay up for years. Steam has its own button next to it.

## Sound

| Time | Song from the game | Why |
|---|---|---|
| 0:00 to 0:21 | Lantern Road (cozy) | Calm start, 2 minutes long, so there is room to choose a part |
| 0:21 to 0:50 | Oathbreaker (epic) | Takes over with the golden flash, ends with the last hit of the raid |
| 0:50 to 0:55 | Hearthlight (cozy) | Home again |

I chose them by mood and length from the game's song list; I can't listen to them. **The owner should listen first.** If one change is
too much, use The Last Gate (epic, 2:34) for everything. Keep the game's own sounds in, quieter than the music: the axe, the anvil, the hit,
the golden flash, the fire at the end.

## Words on screen

- The game's own font, light cream with a dark edge, low in the middle, never over the health bars.
- Each line stays at least 1.5 seconds. Nothing flies in; a short fade is enough.
- Readable when the video is 600 pixels wide. Check that before the upload.
- For other languages later: keep a version of the video without the words.

## How to record the clips (after "Unity is free")

1. Work in a copy, with profiles made for this. The owner's save is never opened.
2. Game view at exactly 1920 x 1080. The game's clock is fixed to 60 steps a second (`Time.captureFramerate = 60`) and every frame is saved as
   a picture, so nothing stutters even when saving is slow.
3. Each clip is 2 seconds longer than needed on both ends. Pictures to video with ffmpeg: H.264, `-crf 12`, for cutting.
4. Final file: MP4, H.264 high, 60 frames a second, about 20,000 Kbps, AAC 320 Kbps at 48 kHz. Steam asks for 5,000 Kbps or more.
5. Sound is not in the pictures: the songs come from the files in `Resources/Music`, the game sounds from `Resources/Sfx`, laid under the right frames.
6. Disk space: one minute of PNG frames is about 12 GB (3,600 pictures of roughly 3.5 MB). Record clip by clip and delete the pictures after each one.
7. Memory: wait until nobody plays a game on the PC. Unity needs 3 to 4 GB.

## Must not be seen

TEMP pictures, buttons and lines for testing, help windows, error lines, real people's names, the mouse pointer unless the shot is about a click,
and any feature that will not be in the first release.

## Check before recording

- Shot 10 uses the reactions above the players. In the code they are still plain words, marked as temporary. Draw them first or leave them out.
- Shot 11 says "every weekend": raids are open on Saturday and Sunday in the game's rules today.
- The special attack pictures were TEMP in the screenshots I saw (about 1 AM on December 20); finished ones were added after that. Look again.

## Two short versions

- **15 seconds** for posts: shots 1, 2, 4, 7, 11 (last hit), 12.
- **6 seconds, looping, no sound** for the store text: the fire with four players (shot 1), longer.
