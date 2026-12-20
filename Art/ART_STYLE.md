# Pachari art style

**Read this before making or changing any art: images, icons, backdrops, UI art or generated textures.**

The reference for the look is the **camp fire scene** (`Art/Camp/build_camp.py`, shown on the Camp screen) and the **skill backdrops** (`Assets/Pachari/Art/SkillBackdrops/`): moonlit night, warm lantern light, dark outlines and dithered texture. The **icons** (`Art/Icons/build_icons.py`) are graded to match them. New art should look like it belongs in those scenes.

In one line: **dark, gritty, low-key pixel art.** A cold moonlit world, crisp texels, a small limited palette, and warmth used sparingly as the focal point.

---

## 1. Core rules

1. **Real pixel art, not smooth art.**
   - Every image is made at a small texel resolution, then shown scaled up with point (nearest) filtering.
   - No soft airbrushed gradients, blur, glows made of transparency, or anti-aliased edges.
   - Light and shade go in **visible steps** (stepped ramps, ordered dither), never smooth fades.
2. **Dark and low key.**
   - Most of the image sits in near-blacks, slate blues and dark earth browns.
   - The scene is lit by cold moonlight. Bright values are rare and reserved for what matters.
3. **Warm light is the focal point.**
   - Fire, embers and glowing things are the only saturated, bright colours.
   - Keep them small. If everything glows, nothing does.
4. **Limited palette.**
   - Pick colours from the palettes below (or a ramp built the same way), quantized to a fixed list.
   - Don't use arbitrary RGB values.
5. **Worn and grounded.**
   - Charred wood, sooty stones, scuffed metal, mud.
   - Nothing glossy, clean or cartoon-bright.
6. **Low distraction.**
   - This is an idle game and the art sits behind UI text.
   - Backgrounds stay calm and dark so text and icons read on top of them.

## 2. Palette

### Scene palette (camp fire, backgrounds)

From `Art/Camp/build_camp.py`. The backdrop is quantized to exactly these colours:

| Role | Colours |
|---|---|
| Cold near-blacks and slate (night, shadow, stone) | `#0b0c12` `#14161f` `#1e212d` `#2c3040` `#414659` `#636a80` |
| Dark earth and mud | `#1a1714` `#2a231c` `#3a3026` |
| Wood, bark, leather browns | `#21160f` `#36241a` `#523627` `#74503a` `#4a2418` `#7a3a1e` `#9c5a32` |
| Fire (sparse, the focal point) | `#6e2416` `#b3561f` `#e0923a` `#f5cf78` |

- The fire colours are the same four used by the animated flame in Unity (`PixelFire`: Ember, Burnt, Orange, Pale). Keep them in sync.
- The camp scene deliberately uses **no greens**: warm firelight over green ground turns muddy olive. Outdoor scenes that need foliage should use the dark, desaturated greens from the icon ramps (`#121c14` → `#4a6a30`), never bright greens.

### Icon ramps (items, skills, buttons)

`Art/Icons/build_icons.py` uses one **ramp of 4-6 colours per material**, dark to light:

- **Hue-shifted:** shadows lean cool (blue/purple), highlights lean warm. For example, metal runs `#1c1e2c` → `#d6dde4` and wood runs `#24140e` → `#c08c58`.
- **Darkest step is almost black,** so shapes sit into the dark UI.
- **Pure white is rare:** only the top step of a few shiny or glowing materials.

### UI colours (for reference)

| Role | Colour |
|---|---|
| Screen | `rgb(24, 26, 31)` |
| Panels | `rgb(34, 37, 44)` |
| Slots | `rgb(44, 47, 56)` |
| Gathering | green `rgb(110, 190, 120)` |
| Crafting | amber `rgb(230, 170, 80)` |
| Combat | red `rgb(220, 100, 95)` |
| Gold accent and Bank | `rgb(214, 186, 112)` |
| Camp | `rgb(179, 86, 31)` |

## 3. Pixel rules

- **Fixed texel size.** Pick a resolution and keep one texel = one art pixel everywhere in that image. Never mix resolutions in one picture.

  | Art | Size | Shown at |
  |---|---|---|
  | Scenes | 480×270 texels (the camp; ×4 = 1920×1080) | ×4 |
  | Characters | 96×96, same texel density as the scene | ×4 |
  | Icons | 32×32 | 1× in lists, 2× in headers and the bank (whole-number scales only) |

- **Import settings.** Images under `Assets/Pachari/Art/` are imported automatically by `Editor/PixelArtImporter.cs`: point filter, no mipmaps, uncompressed. Keep new art there so it stays crisp.
- **Locked orthographic camera.**
  - Scenes are rendered with an ortho camera pitched 35°.
  - Icons use an ortho camera with the key light from the **upper left** and a cool fill from the lower right.
- **Outlines (icons).**
  - Give icons a dark 1-texel outline, a warm near-black purple `#140a12`.
  - On the light side (top and left) it takes a slight tint of the material it wraps.
- **Lantern-lit shading (icons).** To match the backdrops:
  - The body of each shape sits in the mid tones; the edge facing the light catches the warm top steps of its ramp, like lamplight.
  - Edges on the shadow side, and texels just below another material, drop one step.
  - Every ramp is graded the same way: a little more saturation, maroon-purple shadows, amber highlights.
  - A little random noise on each texel's shade gives surfaces the uneven grain of the backdrops (burlap, planks, stone). A regular checker dither looks too mechanical at 32 texels. Shiny metal and glass get less.
  - The brightest spot of each larger shiny part gets a warm near-white glint.
- **Dither, not blur.** Scenes use a light ordered dither when quantizing, so light falloff steps instead of smearing.
- **Readable at size.** Check every image at its real size, not just zoomed in.
  - Thin lines and single dots break up at 32 texels and can read as faces (rings on a log end and a dot on a star both did).
  - Make features at least 2 texels thick, or drop them.
- **Lean and silhouette (icons).** Tools lean up and to the right. Each icon should read from its silhouette alone.

## 4. Light and mood

- **Key light:** firelight (or another warm source) is the only warm light, and it sits low and local.
- **Fill:** cold moonlight (blue-violet, about `(0.5, 0.6, 1.0)`) over everything, plus a cool rim light from behind.
- **Shadows:** go to the cool near-blacks, never to grey or brown mush.
- **Animation:**
  - Light that flickers changes in **stepped levels** (for example in 0.1 opacity steps), not smooth fades.
  - The flame steps its simulation at about 8 per second and is drawn at 30 fps.
- **Glowing things:** fire, magic orbs, glowing flowers and crystals are shaded from a bright core to a deep rim (or pale base to dark tips for flame). Don't light them with the sun.

## 5. How art is made here

Art is built by **Python scripts run in Blender** (through the Blender MCP), then rendered and quantized to the palette. Nothing is hand-painted, so every image can be rebuilt.

| Art | Script | Output |
|---|---|---|
| Camp scene, light layers, figures | `Art/Camp/build_camp.py` | `Assets/Pachari/Art/Camp/` |
| Skill, item and button icons | `Art/Icons/build_icons.py` | `Assets/Pachari/Art/Icons/` |
| Background music (an original slow cave theme, synthesised, seamless loop) | `Art/Music/build_music.py` | `Assets/Pachari/Resources/Music/cave_theme.ogg` |
| Action sounds, moments and clicks (one per skill and per cue, 2 to 5 takes each) | `Art/Sfx/build_sounds.py` | `Assets/Pachari/Resources/Sfx/<skill>_<n>.ogg` |

### Running the icon builder

```python
__file__ = r"<repo>\Art\Icons\build_icons.py"; exec(compile(open(__file__).read(), __file__, "exec"))
```

- **Preview mode:** set `ICON_PREVIEW = ["item_iron_ore", ...]` and `ICON_PREVIEW_DIR = r"<folder>"` before running. It renders only those icons into that folder, and leaves the game files and the .blend alone.
- **New icons:** add them as a prop function plus an entry in `PROPS`/`ITEM_PROPS`, using the existing helpers (`slab`, `rod`, `ball`, `leaf`, `rock`, `cyl`) and a ramp from `RAMPS`.
- **Two-pass render:** each icon is rendered twice, once for lighting and once for material IDs.
  - Each 8×8 block becomes one texel, coloured from its material's ramp.
  - Then the selective outline is added.
- **At most 7 materials per icon.**
- **Naming:**

  | Icon type | File name |
  |---|---|
  | Skills | `skill_<skill id>.png` |
  | Items | `item_<item id>.png` |
  | Camp / Bank buttons | `nav_camp.png`, `nav_bank.png` |

- **Hooking up in Unity:** `Pachari > Create Default Skills` and `Pachari > Create Gathering Actions` assign the icons to the assets.

### Art written in C#

If art is generated in C# instead (for example `Editor/ProgressionContentGenerator.cs`), it must follow the same rules:
- a small texel resolution, scaled up with point filtering
- colours from the palette, in stepped bands or dither rather than smooth lerps
- shapes with hard pixel edges

## 6. Do and don't

**Do**
- Make it look like it belongs around the camp fire at night.
- Use the palette and stepped ramps.
- Keep backgrounds dark and calm behind text.
- Use warm light sparingly as the focal point.
- Check art at its real size in the game.

**Don't**
- Smooth gradients, soft translucent shapes, blurred glows, or anti-aliased vector-style shapes.
- Bright, saturated or pastel scenes; pure white highlights everywhere.
- Mixed resolutions or non-integer scaling in one image.
- Clean or glossy "mobile game" rendering.
- Details thinner than they can be drawn at their real size.

## 7. Current state

| Art | Status |
|---|---|
| Camp scene, skill backdrops, all 13 skill icons, Camp/Bank buttons, and the 28 gathered-item icons (ores, logs, fish, herbs) | Follow this guide |
| Crafted items (cooked fish, bars, tonics, gear) | No icons yet. They should be added to `build_icons.py` in the same style as the gathered items. |
