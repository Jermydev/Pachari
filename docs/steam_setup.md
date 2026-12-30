# Steam: what to set on the Steamworks page

The game side is finished. Achievements, cloud saves and the line your friends see only start working when the steps
below are done on the Steamworks page of Pachari's own app. Until then the game uses number 480, Valve's public test
app, and simply plays without them. Menu names on the Steamworks site change now and then, so look for the closest one.

After every change on the site, open the **Publish** tab and publish it. Without that, nothing reaches the game.

## 1. Use your own app number

1. Find the App ID on the Steamworks page of Pachari.
2. Open `PachariGame/steam_appid.txt` and replace `480` with that number. Nothing else goes in the file.
3. Builds copy this file next to the game by themselves, so testers can start it outside Steam. Do **not** upload
   `steam_appid.txt` to Steam with the released game. Leave it out of the depot.
4. Every tester needs the app in their Steam library (a beta key or a place in your partner group).

The maker's name in Unity (Edit, Project Settings, Player) is `Pachari Games`. It is part of the folder where saves are kept,
so leave it as it is. Until December 20, 2026 it said `DefaultCompany`: the first start of a newer version copies the saves
and settings from there by itself and leaves the old folder alone (`Scripts/Save/OldHome.cs`).

## 2. Achievements

Page: **Stats & Achievements**, then **Achievements**.

Add one line for each row below. The API name must be copied exactly, capital letters included. Leave "Progress stat"
empty and "Set by" on Client. Rows marked Yes under Hidden get the hidden tick: Steam then shows only the name until they
are earned.

Each one needs two square pictures, 256 x 256: one in colour (earned) and one in grey (not yet). They are in
[steam_store/achievements](steam_store/achievements): `<API name>.png` is the earned one, `<API name>_locked.png` the grey one.

Players who earned something earlier lose nothing. When they open a profile, the game sends everything that profile
already has.

<!-- achievement list: written by the game, do not edit by hand -->

| API name | Display name | Description | Hidden? |
|---|---|---|---|
| `ACH_LEVEL_10` | Getting the Hang of It | Reach level 10 in any skill. | No |
| `ACH_LEVEL_30` | Skilled Hands | Reach level 30 in any skill. | No |
| `ACH_LEVEL_60` | Seasoned | Reach level 60 in any skill. | No |
| `ACH_LEVEL_99` | Master of One | Reach level 99 in any skill. | No |
| `ACH_ALL_20` | Jack of All Trades | Reach level 20 in every skill. | No |
| `ACH_TOTAL_500` | Well Rounded | Reach 500 levels in all your skills together. | No |
| `ACH_TOTAL_1000` | A Life's Work | Reach 1,000 levels in all your skills together. | No |
| `ACH_FIRST_GATHER` | First Haul | Bring something home from the wild for the first time. | No |
| `ACH_FIRST_CRAFT` | First Craft | Make something with your own hands for the first time. | No |
| `ACH_FIRST_HARVEST` | Green Thumb | Harvest a crop from your plots. | No |
| `ACH_HARVEST_500` | Field Hand | Harvest 500 crops. | No |
| `ACH_ACTIONS_1000` | Busy Hands | Gather or make something 1,000 times. | No |
| `ACH_ACTIONS_25000` | Never Idle | Gather or make something 25,000 times. | No |
| `ACH_ACTIONS_250000` | Tireless | Gather or make something 250,000 times. | No |
| `ACH_BREW_1` | Something Is Bubbling | Collect a brew from a cauldron. | No |
| `ACH_CAULDRONS_5` | Five on the Fire | Own all five cauldrons. | No |
| `ACH_POTIONS_5000` | Bottled Up | Brew 5,000 potions. | No |
| `ACH_ALL_BREWS` | A Sip of Everything | Drink every kind of brew once. | No |
| `ACH_FIRST_KILL` | First Blood | Defeat your first enemy. | No |
| `ACH_KILLS_100` | Monster Hunter | Defeat 100 enemies. | No |
| `ACH_KILLS_1000` | Slayer | Defeat 1,000 enemies. | No |
| `ACH_KILLS_10000` | Legion of One | Defeat 10,000 enemies. | No |
| `ACH_FIRST_BOSS` | Big Game | Defeat your first boss. | No |
| `ACH_BOSSES_25` | Boss Rush | Defeat 25 bosses. | No |
| `ACH_GOLDEN_1` | All That Glitters | Defeat a golden enemy. | No |
| `ACH_GOLDEN_25` | Golden Touch | Defeat 25 golden enemies. | No |
| `ACH_CONTRACT_1` | Hired Blade | Finish a contract from the notice board in town. | No |
| `ACH_CONTRACT_50` | Garrick's Best | Finish 50 contracts from the notice board in town. | No |
| `ACH_FIRST_DUNGEON` | Delver | Complete your first dungeon. | No |
| `ACH_ALL_DUNGEONS` | Vault Breaker | Complete every dungeon. | No |
| `ACH_COMBAT_50` | Veteran | Reach level 50 in Knight, Ranger, Mage or Defense. | No |
| `ACH_COMBAT_99` | Warlord | Reach level 99 in Knight, Ranger, Mage or Defense. | No |
| `ACH_FIRST_FALL` | Back on Your Feet | Fall in battle once. Everyone does. | Yes |
| `ACH_WITHSTOOD_1` | Not Today | Block a heavy blow with your stance. | No |
| `ACH_WITHSTOOD_1000` | Like a Wall | Block 1,000 heavy blows with your stance. | No |
| `ACH_STRUCK_BACK_100` | Right Back at You | Block a heavy blow and strike back, 100 times. | No |
| `ACH_OWN_ARMOR` | Made It Myself | Wear all four pieces of an armor set that you made. | No |
| `ACH_ACT_1` | One Fire | Finish Act 1 of the story. | No |
| `ACH_ACT_2` | Five Boats | Finish Act 4 of the story. | No |
| `ACH_ACT_3` | Are You Warm Enough? | Finish Act 8 of the story. | Yes |
| `ACH_ACT_4` | The Top Button | Finish Act 12 of the story. | Yes |
| `ACH_QUESTS_10` | Contract Worker | Finish 10 quests from the Quest Board. | No |
| `ACH_QUESTS_ALL` | Guild Legend | Finish every quest on the Quest Board. | No |
| `ACH_BOUNTY_1` | Odd Jobs | Finish a daily bounty from the Quest Board. | No |
| `ACH_BOUNTY_30` | Reliable Hand | Finish 30 daily bounties from the Quest Board. | No |
| `ACH_BOUNTY_SWEEP` | Clean Sweep | Finish all three daily bounties from the Quest Board in one day. | No |
| `ACH_BOUNTY_DAYS_10` | Regular | Finish all three daily bounties on 10 different days. | No |
| `ACH_STORIES` | Lost Pages | Find every story page for your journal. | No |
| `ACH_NIGHTS_ALL` | Night Owl | See every campfire night in the story. | No |
| `ACH_PEOPLE_ALL` | I Know These People | Read the page of every person in your journal. | No |
| `ACH_GOLD_10K` | Pocket Money | Earn 10,000 gold. | No |
| `ACH_GOLD_1M` | Fortune | Earn 1,000,000 gold. | No |
| `ACH_GOLD_100M` | Dragon's Hoard | Earn 100,000,000 gold. | No |
| `ACH_MAP_1` | X Marks the Spot | Put a treasure map together and dig up its treasure. | No |
| `ACH_PET_1` | A Friend for the Road | Find your first companion. | No |
| `ACH_PET_GROWN` | All Grown Up | Raise a companion until it is fully grown. | No |
| `ACH_TOWN_1` | First Wall Up | Upgrade or build your first building. | No |
| `ACH_TOWN_10` | Builders | Upgrade your town by 10 levels. | No |
| `ACH_TOWN_ALL` | Town Reborn | Upgrade every building in town to its highest level. | No |
| `ACH_CAMP_GOAL` | Pulling Together | Finish one of the daily camp tasks. | No |
| `ACH_CAMP_GOALS_25` | Camp Hero | Finish 25 daily camp tasks. | No |
| `ACH_CAMP_10H` | Good Company | Spend 10 hours in camp with other players. | No |
| `ACH_CAMP_100H` | Campfire Veteran | Spend 100 hours in camp with other players. | No |
| `ACH_CAMP_FULL` | Full House | Be in a full camp with three other players. | No |
| `ACH_RAID_JOINED` | Into the Fray | Join a weekend raid. | No |
| `ACH_RAID_1` | Raid Victor | Win a weekend raid. | No |
| `ACH_RAID_10` | Raid Veteran | Win 10 weekend raids. | No |
| `ACH_TRADE_1` | Fair Trade | Trade with another player at your camp. | No |
| `ACH_TRADE_25` | Merchant Prince | Trade with other players at your camp 25 times. | No |

<!-- end of the achievement list -->

If an achievement is added or changed in the game, run **Pachari > Steam > Write the Steamworks lists** in Unity. It
writes this table again. A test fails until that is done.

## 3. Cloud saves

Page: **Cloud** (Steam Cloud settings). This uses "Auto-Cloud": Steam copies the files itself before the game starts and
after it closes.

| Setting | Value |
|---|---|
| Byte quota per user | `20000000` |
| Number of files allowed per user | `10` |

Add one Auto-Cloud path:

| Field | Value |
|---|---|
| Root | `WinAppDataLocalLow` |
| Subdirectory | `Pachari Games/Pachari/saves` |
| Pattern | `slot*.json` |
| OS | All OSes |
| Recursive | No (leave it off) |

- Leave **Recursive** off. The folder `saves/thispc` holds what this one PC saved last and must stay on it.
- Leave **dynamic cloud sync** (syncing while the Steam Deck sleeps) off. The game would keep both saves if it happened, but it is
  better not to change files under a running game.
- Leave "Enable cloud support for developers only" **on** until you have tested it, then switch it off.
- The Steam Deck plays the Windows version, so it needs no path of its own. Only if you ever ship a Linux or Mac version, add
  a root override: Linux `LinuxHome` with `.config/unity3d/Pachari Games/Pachari/saves`, Mac `MacAppSupport` with
  `Pachari Games/Pachari/saves`.

**Two versions of the game.** A save from a newer version is never opened or written over by an older one: its card says "This
save was made by a newer version of Pachari. Update the game to open it." For this to work, raise `SaveData.CurrentVersion` in
every release that adds something to the save.

What the player sees: if a profile was played on two PCs while one of them was offline, the title screen says "Played on
two PCs" and shows both saves with the time, total level, gold and best skills. They pick one. The other one is kept on that PC
as `saves/thispc/slot1.notpicked` (or 2, 3) until the next time. To bring it back for a player: close the game, delete
`slot1.json` and `thispc/slot1.copy`, and rename the `.notpicked` file to `slot1.json` in the `saves` folder.

Settings such as volume and screen size are not synced on purpose: they belong to each PC.

### How to test it

1. Play on PC A, close the game, wait until Steam says the cloud is up to date.
2. Start on PC B. The profile must be there, with no question asked.
3. Put PC B in offline mode and play a minute. Play a minute on PC A too. Go online again on PC B and start the game.
4. Steam may ask first which files to use. Whatever you pick, the game then shows both saves and asks.

## 4. The line your friends see

Page: **Community**, then **Rich Presence** (Rich Presence localization).

1. Upload `docs/steam_rich_presence.txt` (it is the English text).
2. Publish.
3. To check it, open your own profile in a browser while you play, or ask a friend to look at their friends list. Steam also has a
   test page: `https://steamcommunity.com/dev/testrichpresence`.

Friends then see lines like "Mining, level 42, in camp with 2 friends". No player names are sent. Players can switch it off
in Settings with "Show friends what I am doing".

The other languages come before release: the same file with a block for each language. Skill names are translated in the
game already.

## 5. Steam Deck and controllers

1. Page **Application**, **Steam Input**: choose the template **Gamepad**. The game reads an ordinary gamepad.
2. Store page, controller support: choose **Full controller support** after you have played an hour with a controller yourself.
3. On the Deck, use Proton (the Windows version). No launch options are needed.
4. When the store page is up, ask for the **Steam Deck compatibility review** (Technical Tools on the Steamworks page).

What Valve checks, and where the game stands:

| Check | In the game |
|---|---|
| Everything works with the controller | Yes, see the button list below |
| The right button pictures | The bar at the bottom shows A, B, X, Y and LB, RB, as on the Deck |
| Keyboard opens for text fields | The game asks Steam for it when you choose a text field |
| Text readable at 1280 x 800 | The game starts with larger text on a Deck |
| Starts without a launcher | Yes |
| Plays without internet | Yes |

This was built without a Deck at hand. Please try it on a real one before asking for the review.

### Buttons

The names are those of the Deck and an Xbox controller, with PlayStation in brackets.

| Button | What it does |
|---|---|
| Left stick or cross | Go to the next thing in that direction. Left and right also move a slider. |
| A (Cross) | Choose, as a mouse click. On a text field it opens the Deck's keyboard. |
| B (Circle) | Close the top window or menu, or go to the skill list |
| LB and RB (L1 and R1) | Previous and next tab. In the skill list, or on a skill without tabs: previous and next skill. |
| LT and RT (L2 and R2) | Previous and next page: the skill, Camp, Town, Bank, Quests, Shop |
| X (Square) | Bank |
| Y (Triangle) | Search box of the page, or the search in the journal |
| Menu (Options) | Settings |
| View (Share) | Records |
| Right stick | Scroll |
| Right stick pressed in (R3) | In a fight: drink a potion now. The bar at the bottom says so while there is one. |
