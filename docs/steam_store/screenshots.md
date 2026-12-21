# Screenshots

Ten pictures, 1920 x 1080, taken from the real game, in [screenshots/](screenshots/). Seven were taken on December 21, 2026 about noon, with the names,
pictures and numbers of that day (01, 02, 03, 04, 07, 08, 10). The other three (05, 06, 09) are from that morning. Their scenes were played again at noon and
compared side by side, and nothing important had changed, so they stay. Rules: [steam_facts.md](steam_facts.md).

**The order for the store (a proposal, the owner decides).** The first four count most. The numbers in the file names are only names.

| Place | File | What is on it | Why there |
|---|---|---|---|
| 1 | 03_starfall_tyrant | The mage casts his spell at the Starfall Tyrant, who is at half health with his hammer coming | A fight says "game" at once. Two big figures on a dark ground: the clearest of all when small. One player alone, as the game is meant first |
| 2 | 02_camp | Four at the fire, pets, a banner and raid trophies, camp tasks, two lines of talk | The heart of the game and its warmest picture |
| 3 | 05_town | The town partly raised, the Library open with its bonus | Bright and easy to read when small; a long goal that can be seen |
| 4 | 01_duskwyrm_raid | Four players against Duskwyrm (level 99), Arrow Rain landing, "Scales of Night" coming | The strongest monster, and the game together. Not first: when small, the panels take more room than the dragon |
| 5 | 04_fishing | Glowmoss Grotto at level 47, the bar at the bottom running | The idle loop in a dark, beautiful place |
| 6 | 10_quest_board | Act 1, the first stop with three quests: farming, cooking, leather hoods | There is a story, and it asks for every skill |
| 7 | 08_bank | Tabs, many icons, the Cloak of the Sleepless King open | How much there is to collect |
| 8 | 06_smithing | Swords at level 61, the Bloodstone Sword chosen, materials there | Gathering leads to gear |
| 9 | 07_party_roles | The Party page: raid bosses, supplies, rewards, each player with a role | What group play looks like |
| 10 | 09_welcome_back | After 9 hours away: finds and a level | The idle promise. Last, because it is a window over a dim page |

If only nine are wanted, leave out 07_party_roles: the raid shows the group already. All ten are fine for all ages; mark them so, and mark all ten as gameplay.

No picture tells a turn of the story: Ansel is only named in act 1, as the lamplighter, and nobody else from later acts is on any of them.

## Rules for every picture

- A filled profile made for the pictures, never the owner's own save. Language English, normal text size, all three skill groups open on the left.
- Not on the picture: anything that says TEMP, the buttons for testing, help windows, red error lines, the mouse pointer, a message that covers something.
- Names that are clearly made up (Ember, Clover, Thimble, Soot). The three friends are pretend players. No names that look like real people, and none from the story: Wren, Bramble, Ashe, Tobin, Marla, Idda, Ysolde, Hale, Garrick, Ansel and the other names of the twelve acts belong to the story, never to a pretend player.
- Numbers that fit together: a level 45 miner does not own the best sword in the game.
- The picture stays as the game drew it: no added words, no frame, no drawn-in effects. Only the testing buttons are hidden.

## What was set up for the pictures

All of it is drawn by the game itself; this is what was put in place before.

- **Every picture:** a made profile called Soot with chosen levels, gold, bank and gear; the story set to a fitting stop; finished set rewards already taken (not on 05, 06 and 09, where "What next" still says so). Hidden: the buttons for testing, the clock, the name of the song, small messages and "new" cards.
- **01, 07:** the three friends are pretend players run by the test tool. The raid was opened on a weekday for testing, and the label that says so was hidden. The supplies were given to the group for free. The fight itself ran by the game's own rules, quickly, down to 64 percent; then the two special attacks were set to nearly ready and ready and the boss move was brought forward.
- **04, 05, 06:** the same three friends sit in the camp; on 04 the pet otter came by itself.
- **02:** pretend friends; their two chat lines, the camp tasks, four of the pets (a fifth comes by itself in the game) and the three raid trophies (Tidemother, Galeshriek, Cinderhorn, which a level 72 player can have beaten) were set.
- **03:** the Tyrant was set to 60 percent health, both special attacks nearly full, his hammer brought forward.
- **08:** the Cloak was put into the bank.
- **10:** stops 1 to 4 done, the three quests of stop 5 partly done, 1 wheat and about 200 pine logs in the bank.

## Taking them again

`film/store.sh` takes all ten, see [trailer.md](trailer.md) for how to set up the test copy. One alone: `film.sh p_5` (camp and bank), `p_2` (raid and party), `p_3` (mage), `p_6` (Quest Board), `p_1` (town, fishing, smithing), `p_4` (welcome back).
Fights are never the same twice: look at `d_raid1` to `d_raid3` and `p_mage1` to `p_mage6` and choose; `store.sh <folder> copy` then only copies.

**The Quest Board with the painted faces:** the scene needs no change. When the faces are in the game, run `film.sh p_6` and copy `pics/p_quests.png` over `10_quest_board.png`. This was tried once with the faces put in for the test (Ansel and Wren show up beside their quests) and took under a minute.
