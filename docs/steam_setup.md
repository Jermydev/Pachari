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

Before the first public build, also decide the company name in Unity (Edit, Project Settings, Player). It says
`DefaultCompany` now, and it is part of the folder where saves are kept. Changing it later makes the game look in a new,
empty folder, so old saves would have to be moved by hand. If you change it, change the path in step 3 as well.

## 2. Achievements

Page: **Stats & Achievements**, then **Achievements**.

Add one line for each row below. The API name must be copied exactly, capital letters included. Leave "Progress stat"
empty and "Set by" on Client. Rows marked Yes under Hidden get the hidden tick: Steam then shows only the name until they
are earned.

Each one needs two square pictures, 256 x 256: one in colour (earned) and one in grey (not yet). They are not made yet.

Players who earned something earlier lose nothing. When they open a profile, the game sends everything that profile
already has.

<!-- achievement list: written by the game, do not edit by hand -->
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
| Subdirectory | `DefaultCompany/Pachari/saves` |
| Pattern | `slot*.json` |
| OS | All OSes |
| Recursive | No (leave it off) |

- Leave **Recursive** off. The folder `saves/thispc` holds what this one PC saved last and must stay on it.
- Leave **dynamic cloud sync** (syncing while the Steam Deck sleeps) off. The game would keep both saves if it happened, but it is
  better not to change files under a running game.
- Leave "Enable cloud support for developers only" **on** until you have tested it, then switch it off.
- The Steam Deck plays the Windows version, so it needs no path of its own. Only if you ever ship a Linux or Mac version, add
  a root override: Linux `LinuxHome` with `.config/unity3d/DefaultCompany/Pachari/saves`, Mac `MacAppSupport` with
  `DefaultCompany/Pachari/saves`.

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
| LB and RB (L1 and R1) | Previous and next tab. On a page without tabs: previous and next skill. |
| LT and RT (L2 and R2) | Previous and next page: the skill, Camp, Town, Bank, Quests, Shop |
| X (Square) | Bank |
| Y (Triangle) | Search box of the page, or of the bank |
| Menu (Options) | Settings |
| View (Share) | Records |
| Right stick | Scroll |
