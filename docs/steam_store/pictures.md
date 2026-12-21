# Store pictures

All in [pictures](pictures). Sizes are Steam's, see [steam_facts.md](steam_facts.md). One scene for all: the knight, the archer and the mage at
the camp fire, the same three figures and the same clearing as in the game.

| File | Use on Steam | Notes |
|---|---|---|
| `header_capsule_920x430.png` | Header capsule | |
| `small_capsule_462x174.png` | Small capsule | Checked at 184 x 69 and 120 x 45: the name stays readable |
| `main_capsule_1232x706.png` | Main capsule | |
| `vertical_capsule_748x896.png` | Vertical capsule | |
| `page_background_1438x810.png` | Page background | The game's own camp by moonlight, darker |
| `library_capsule_600x900.png` | Library capsule | With the whole logo |
| `library_header_920x430.png` | Library header | Same picture as the header capsule |
| `library_hero_3840x1240.png` | Library hero | No words. Place the logo at the bottom left. |
| `library_logo_978x720.png` | Library logo | See-through, the whole logo |
| `library_logo_name_only_1280x267.png` | Library logo, second choice | Only the letters |
| `shortcut_icon_256x256.png`, `shortcut_icon_512x512.png` | Shortcut icon | The fire from the logo |
| `app_icon_184x184.jpg` | App icon | Same |
| `event_cover_800x450.png`, `event_header_1920x622.png` | First news post | |

The 60 pairs of achievement pictures are in [achievements](achievements), named after the API names in
[steam_setup.md](../steam_setup.md). `_locked` is the grey one for "not earned yet".

Not made: bundle header.

## How they are made

1. Three paintings by OpenAI image generation through Codex, from our own descriptions and the game's own pictures:
   `Art/Store/key_wide.png` (1672 x 941), `key_tall.png` (1024 x 1536), `hero_wide.png` (2172 x 724).
2. `Art/Store/make_store_pictures.ps1` cuts them to size and puts the real logo on them
   (`PachariGame/Assets/Pachari/Art/Logo/pachari_campfire_logo.png`). The letters are the pixels of that file; only their dark edge is drawn anew.

To change something, change a painting or a number in the script and run it again. It makes every file in a few seconds and does not need Unity.

## Good to know

- The hero is enlarged 1.8 times, because the generator does not paint larger. It looks clean, only a little softer than the rest.
- Steam keeps the middle 860 x 380 of the hero always visible. The fire and the archer are inside it; in a very narrow window the knight and the mage
  can be cut at the side. Look at it in Steam's preview.
- On store pages Steam tints the page background by itself.
- The game has its own icon already (`Resources/UI/game_icon.png`, set as the default icon in Project Settings, Player). Nobody compared it with `shortcut_icon_512x512.png`; use the same fire on both if they differ.
